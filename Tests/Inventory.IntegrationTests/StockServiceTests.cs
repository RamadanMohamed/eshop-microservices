using BuildingBlocks.Messaging.Events;
using Inventory.Api.Models;
using Inventory.Api.Services;
using Marten;
using Microsoft.Extensions.Logging.Abstractions;
using Testcontainers.PostgreSql;
using Xunit;

namespace Inventory.IntegrationTests;

/// <summary>
/// Runs the Inventory stock logic against a real Postgres in Docker (Testcontainers).
/// Needs a Docker engine; in CI they run on the GitHub-hosted Linux runner.
/// </summary>
[Trait("Category", "Integration")]
public class StockServiceTests : IAsyncLifetime
{
	private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder().WithImage("postgres:16").Build();
	private DocumentStore _store = default!;

	public async Task InitializeAsync()
	{
		await _postgres.StartAsync();
		// Same document setup as Inventory.Api/Program.cs
		_store = DocumentStore.For(options =>
		{
			options.Connection(_postgres.GetConnectionString());
			options.Schema.For<InventoryItem>().UseOptimisticConcurrency(true);
			options.Schema.For<StockReservation>();
			options.Schema.For<StockMovement>().Index(x => x.ProductId);
			options.Schema.For<ProcessedReturn>();
		});
	}

	public async Task DisposeAsync()
	{
		_store.Dispose();
		await _postgres.DisposeAsync();
	}

	private async Task<Guid> Stock(int onHand)
	{
		var productId = Guid.NewGuid();
		await using var session = _store.LightweightSession();
		session.Store(new InventoryItem { Id = productId, ProductName = "Phone", OnHand = onHand, ReorderLevel = 1 });
		await session.SaveChangesAsync();
		return productId;
	}

	private async Task<InventoryItem> Load(Guid productId)
	{
		await using var session = _store.QuerySession();
		return (await session.LoadAsync<InventoryItem>(productId))!;
	}

	private StockService NewService(out IDocumentSession session)
	{
		session = _store.LightweightSession();
		return new StockService(session, NullLogger<StockService>.Instance);
	}

	private static List<OrderLineItem> Lines(Guid productId, int quantity) =>
		[new OrderLineItem { ProductId = productId, ProductName = "Phone", Quantity = quantity }];

	[Fact]
	public async Task Reserving_twice_for_the_same_order_holds_stock_once()
	{
		var productId = await Stock(10);
		var orderId = Guid.NewGuid();

		var first = NewService(out var s1);
		await using (s1) Assert.True((await first.Reserve(orderId, Lines(productId, 3), default))!.Succeeded);

		var repeat = NewService(out var s2);
		await using (s2) Assert.True((await repeat.Reserve(orderId, Lines(productId, 3), default))!.Succeeded);

		var item = await Load(productId);
		Assert.Equal(3, item.Reserved);
		Assert.Equal(7, item.Available);
	}

	[Fact]
	public async Task Not_enough_stock_fails_and_holds_nothing()
	{
		var productId = await Stock(2);
		var service = NewService(out var session);
		await using (session)
		{
			var outcome = await service.Reserve(Guid.NewGuid(), Lines(productId, 5), default);
			Assert.False(outcome!.Succeeded);
			Assert.Contains("Not enough stock", outcome.FailureReason);
		}
		Assert.Equal(0, (await Load(productId)).Reserved);
	}

	[Fact]
	public async Task Two_orders_racing_for_the_last_unit_cannot_both_win()
	{
		var productId = await Stock(1);

		async Task<bool> TryReserve()
		{
			var service = NewService(out var session);
			await using (session)
			{
				try
				{
					return (await service.Reserve(Guid.NewGuid(), Lines(productId, 1), default))!.Succeeded;
				}
				// Marten's optimistic-concurrency exception (its namespace moved between Marten versions)
				catch (Exception ex) when (ex.GetType().Name.Contains("Concurrency"))
				{
					return false; // in the app, MassTransit retries this message and it then fails cleanly
				}
			}
		}

		var results = await Task.WhenAll(TryReserve(), TryReserve());

		Assert.Equal(1, results.Count(won => won));
		Assert.Equal(1, (await Load(productId)).Reserved);
	}

	[Fact]
	public async Task Release_gives_stock_back_and_commit_removes_it()
	{
		var productId = await Stock(10);
		var released = Guid.NewGuid();
		var shipped = Guid.NewGuid();

		foreach (var order in new[] { released, shipped })
		{
			var service = NewService(out var session);
			await using (session) await service.Reserve(order, Lines(productId, 2), default);
		}

		var s = NewService(out var session2);
		await using (session2)
		{
			await s.Release(released, default);
			await s.Commit(shipped, default);
			await s.Commit(shipped, default); // duplicate message: no double deduction
		}

		var item = await Load(productId);
		Assert.Equal(0, item.Reserved);
		Assert.Equal(8, item.OnHand);
	}

	[Fact]
	public async Task Restocking_a_return_is_idempotent()
	{
		var productId = await Stock(5);
		var returnId = Guid.NewGuid();

		for (var i = 0; i < 2; i++)
		{
			var service = NewService(out var session);
			await using (session) await service.Restock(returnId, Guid.NewGuid(), Lines(productId, 2), default);
		}

		Assert.Equal(7, (await Load(productId)).OnHand);
	}
}
