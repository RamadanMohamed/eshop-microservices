using BuildingBlocks.Exceptions;
using BuildingBlocks.Marten.Outbox;
using BuildingBlocks.Messaging.Events;
using Marten.Pagination;

namespace Customer.Api.Features;

/// <summary>Loads the caller's profile, creating it from the token on first visit.</summary>
public class ProfileStore(IDocumentSession session, ICurrentUser user)
{
	public async Task<CustomerProfile> GetOrCreateMine(CancellationToken ct)
	{
		var profile = await session.LoadAsync<CustomerProfile>(user.UserId, ct);
		if (profile is not null)
			return profile;

		var names = (user.FullName ?? string.Empty).Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
		profile = new CustomerProfile
		{
			Id = user.UserId,
			UserName = user.UserName,
			Email = user.Email ?? string.Empty,
			FirstName = names.ElementAtOrDefault(0) ?? string.Empty,
			LastName = names.ElementAtOrDefault(1) ?? string.Empty
		};
		session.Insert(profile);
		session.PublishToOutbox(new CustomerRegisteredEvent
		{
			CustomerId = profile.Id,
			UserName = profile.UserName,
			Email = profile.Email,
			FullName = profile.FullName
		});
		await session.SaveChangesAsync(ct);
		return profile;
	}

	public async Task Save(CustomerProfile profile, CancellationToken ct)
	{
		profile.UpdatedAt = DateTime.UtcNow;
		session.Store(profile);
		await session.SaveChangesAsync(ct);
	}
}

// ── Update profile ──────────────────────────────────────────────────────────
public record UpdateProfileRequest(string FirstName, string LastName, string? Phone, bool MarketingOptIn);
public record UpdateProfileCommand(UpdateProfileRequest Profile) : ICommand<CustomerProfile>;

public class UpdateProfileValidator : AbstractValidator<UpdateProfileCommand>
{
	public UpdateProfileValidator()
	{
		RuleFor(x => x.Profile.FirstName).NotEmpty().MaximumLength(50);
		RuleFor(x => x.Profile.LastName).NotEmpty().MaximumLength(50);
		RuleFor(x => x.Profile.Phone).MaximumLength(30).Matches(@"^[\d +()-]*$").When(x => x.Profile.Phone is not null);
	}
}

public class UpdateProfileHandler(ProfileStore store) : ICommandHandler<UpdateProfileCommand, CustomerProfile>
{
	public async Task<CustomerProfile> Handle(UpdateProfileCommand command, CancellationToken ct)
	{
		var profile = await store.GetOrCreateMine(ct);
		profile.FirstName = command.Profile.FirstName;
		profile.LastName = command.Profile.LastName;
		profile.Phone = command.Profile.Phone;
		profile.MarketingOptIn = command.Profile.MarketingOptIn;
		await store.Save(profile, ct);
		return profile;
	}
}

// ── Addresses ───────────────────────────────────────────────────────────────
public record AddressRequest(string Label, string FirstName, string LastName, string AddressLine,
							 string Country, string State, string ZipCode, bool IsDefault);
public record SaveAddressCommand(Guid? AddressId, AddressRequest Address) : ICommand<CustomerAddress>;

public class SaveAddressValidator : AbstractValidator<SaveAddressCommand>
{
	public SaveAddressValidator()
	{
		RuleFor(x => x.Address.Label).NotEmpty().MaximumLength(30);
		RuleFor(x => x.Address.FirstName).NotEmpty().MaximumLength(50);
		RuleFor(x => x.Address.LastName).NotEmpty().MaximumLength(50);
		RuleFor(x => x.Address.AddressLine).NotEmpty().MaximumLength(180);
		RuleFor(x => x.Address.Country).NotEmpty().MaximumLength(50);
		RuleFor(x => x.Address.State).NotEmpty().MaximumLength(50);
		RuleFor(x => x.Address.ZipCode).NotEmpty().MaximumLength(5);
	}
}

public class SaveAddressHandler(ProfileStore store) : ICommandHandler<SaveAddressCommand, CustomerAddress>
{
	private const int MaxAddresses = 10;

	public async Task<CustomerAddress> Handle(SaveAddressCommand command, CancellationToken ct)
	{
		var profile = await store.GetOrCreateMine(ct);
		CustomerAddress address;
		if (command.AddressId is null)
		{
			if (profile.Addresses.Count >= MaxAddresses)
				throw new BadRequestException($"You can save up to {MaxAddresses} addresses.");
			address = new CustomerAddress();
			profile.Addresses.Add(address);
		}
		else
		{
			address = profile.Addresses.FirstOrDefault(a => a.Id == command.AddressId)
				?? throw new NotFoundException("Address", command.AddressId);
		}

		var r = command.Address;
		address.Label = r.Label;
		address.FirstName = r.FirstName;
		address.LastName = r.LastName;
		address.AddressLine = r.AddressLine;
		address.Country = r.Country;
		address.State = r.State;
		address.ZipCode = r.ZipCode;

		// Exactly one default: the first address, or whichever was marked default last
		if (r.IsDefault || profile.Addresses.Count == 1)
			profile.Addresses.ForEach(a => a.IsDefault = a.Id == address.Id);

		await store.Save(profile, ct);
		return address;
	}
}

public record DeleteAddressCommand(Guid AddressId) : ICommand<bool>;

public class DeleteAddressHandler(ProfileStore store) : ICommandHandler<DeleteAddressCommand, bool>
{
	public async Task<bool> Handle(DeleteAddressCommand command, CancellationToken ct)
	{
		var profile = await store.GetOrCreateMine(ct);
		var removed = profile.Addresses.RemoveAll(a => a.Id == command.AddressId) > 0;
		if (!removed)
			throw new NotFoundException("Address", command.AddressId);
		if (profile.Addresses.Count > 0 && !profile.Addresses.Any(a => a.IsDefault))
			profile.Addresses[0].IsDefault = true;
		await store.Save(profile, ct);
		return true;
	}
}

// ── Endpoints ───────────────────────────────────────────────────────────────
public class ProfileEndpoints : ICarterModule
{
	public void AddRoutes(IEndpointRouteBuilder app)
	{
		var me = app.MapGroup("/customers/me").WithTags("My account");

		me.MapGet("/", async (ProfileStore store, CancellationToken ct) => Results.Ok(await store.GetOrCreateMine(ct)));

		me.MapPut("/", async (UpdateProfileRequest request, ISender sender) =>
			Results.Ok(await sender.Send(new UpdateProfileCommand(request))));

		me.MapGet("/addresses", async (ProfileStore store, CancellationToken ct) =>
			Results.Ok((await store.GetOrCreateMine(ct)).Addresses));

		me.MapPost("/addresses", async (AddressRequest request, ISender sender) =>
			Results.Ok(await sender.Send(new SaveAddressCommand(null, request))));

		me.MapPut("/addresses/{addressId:guid}", async (Guid addressId, AddressRequest request, ISender sender) =>
			Results.Ok(await sender.Send(new SaveAddressCommand(addressId, request))));

		me.MapDelete("/addresses/{addressId:guid}", async (Guid addressId, ISender sender) =>
			Results.Ok(await sender.Send(new DeleteAddressCommand(addressId))));

		// Staff
		var admin = app.MapGroup("/customers").WithTags("Customers").RequireAuthorization(EShopPolicies.Admin);

		admin.MapGet("/", async (string? search, int? pageNumber, int? pageSize, IQuerySession session, CancellationToken ct) =>
		{
			IQueryable<CustomerProfile> query = session.Query<CustomerProfile>();
			if (!string.IsNullOrWhiteSpace(search))
			{
				var term = search.Trim();
				query = query.Where(c => c.Email.Contains(term, StringComparison.OrdinalIgnoreCase) ||
										 c.UserName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
										 c.LastName.Contains(term, StringComparison.OrdinalIgnoreCase));
			}
			var page = await query.OrderByDescending(c => c.CreatedAt)
				.ToPagedListAsync(Math.Max(1, pageNumber ?? 1), Math.Clamp(pageSize ?? 20, 1, 100), ct);
			return Results.Ok(new { Customers = page.ToList(), TotalCount = page.TotalItemCount, page.PageNumber, page.PageSize });
		});

		admin.MapGet("/{customerId:guid}", async (Guid customerId, IQuerySession session, CancellationToken ct) =>
			await session.LoadAsync<CustomerProfile>(customerId, ct) is { } profile ? Results.Ok(profile) : Results.NotFound());
	}
}
