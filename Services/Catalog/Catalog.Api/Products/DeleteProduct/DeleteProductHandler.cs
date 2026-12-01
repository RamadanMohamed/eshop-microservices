using BuildingBlocks.CQRS;
using BuildingBlocks.Marten.Outbox;
using BuildingBlocks.Messaging.Events;
using Catalog.Api.Exceptions;
using Catalog.Api.Models;
using FluentValidation;
using Marten;

namespace Catalog.Api.Products.DeleteProduct
{
	public record DeleteProductCommand(Guid Id) : ICommand<DeleteProductResult>;
	public record DeleteProductResult(bool IsSuccess);
	public class DeleteProductCommandValidator : AbstractValidator<DeleteProductCommand>
	{
		public DeleteProductCommandValidator()
		{
			RuleFor(c => c.Id).NotEmpty().WithMessage("Id Is Required");
		}
	}
	public class DeleteProductHandler(IDocumentSession session)
		: ICommandHandler<DeleteProductCommand, DeleteProductResult>
	{
		public async Task<DeleteProductResult> Handle(DeleteProductCommand command,
												CancellationToken cancellationToken)
		{
			if (await session.LoadAsync<Product>(command.Id, cancellationToken) is null)
				throw new ProductNotFoundException(command.Id);

			session.Delete<Product>(command.Id);
			session.PublishToOutbox(new ProductDeletedEvent { ProductId = command.Id });
			await session.SaveChangesAsync(cancellationToken);
			return new DeleteProductResult(true);
		}
	}
}
