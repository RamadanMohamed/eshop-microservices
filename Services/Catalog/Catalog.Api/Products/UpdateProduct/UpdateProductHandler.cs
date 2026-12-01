using BuildingBlocks.CQRS;
using BuildingBlocks.Marten.Outbox;
using BuildingBlocks.Messaging.Events;
using Catalog.Api.Exceptions;
using Catalog.Api.Models;
using FluentValidation;
using Marten;

namespace Catalog.Api.Products.UpdateProduct
{
	public record UpdateProductCommand(Guid Id,
									   string Name,
									   List<string> Category,
									   string Description,
									   string ImageFile,
									   decimal Price,
									   string? Brand = null,
									   List<string>? Images = null,
									   List<ProductVariant>? Variants = null,
									   bool IsActive = true)
					: ICommand<UpdateProductResult>;

	public record UpdateProductResult(bool IsSuccess);

	public class UpdateProductCommandValidator : AbstractValidator<UpdateProductCommand>
	{
        public UpdateProductCommandValidator()
        {
			RuleFor(c => c.Id).NotEmpty().WithMessage("Id Is Required");
			RuleFor(c => c.Name).NotEmpty()
				.WithMessage("Name Id Required")
				.Length(2, 150).WithMessage("Length Should Be in 2 , 150");
			RuleFor(c => c.Category).NotEmpty();
			RuleFor(c => c.Price).GreaterThan(0).WithMessage("Price should greater than 0");
			RuleForEach(x => x.Variants).ChildRules(v => v.RuleFor(x => x.Sku).NotEmpty());
        }
    }
	public class UpdateProductHandler(IDocumentSession session)
			   : ICommandHandler<UpdateProductCommand, UpdateProductResult>
	{
		public async Task<UpdateProductResult> Handle(UpdateProductCommand command, CancellationToken cancellationToken)
		{
			var product = await session.LoadAsync<Product>(command.Id, cancellationToken)
				?? throw new ProductNotFoundException(command.Id);

			product.Name = command.Name;
			product.Category = command.Category;
			CategoryTaxonomy.Apply(product);
			product.Description = command.Description;
			product.ImageFile = command.ImageFile;
			product.Price = command.Price;
			product.Brand = command.Brand;
			product.Images = command.Images ?? product.Images;
			product.Variants = command.Variants ?? product.Variants;
			product.IsActive = command.IsActive;
			product.UpdatedAt = DateTime.UtcNow;
			product.RefreshPrice(DateTime.UtcNow);

			session.Update(product);
			session.PublishToOutbox(new ProductUpdatedEvent
			{
				ProductId = product.Id,
				Name = product.Name,
				CurrentPrice = product.CurrentPrice
			});
			await session.SaveChangesAsync(cancellationToken);
			return new UpdateProductResult(true);
		}
	}
}
