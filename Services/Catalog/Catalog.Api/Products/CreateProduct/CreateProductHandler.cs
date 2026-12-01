using BuildingBlocks.CQRS;
using BuildingBlocks.Marten.Outbox;
using BuildingBlocks.Messaging.Events;
using Catalog.Api.Models;
using FluentValidation;
using Marten;

namespace Catalog.Api.Products.CreateProduct
{
	public record CreateProductCommand(string Name,
									   List<string> Category,
									   string Description,
									   string ImageFile,
									   decimal Price,
									   string? Brand = null,
									   List<string>? Images = null,
									   List<ProductVariant>? Variants = null,
									   bool IsActive = true) : ICommand<CreateProductResult>;

	public record CreateProductResult(Guid Id);

	public class CreateProductCommandValidator : AbstractValidator<CreateProductCommand>
	{
        public CreateProductCommandValidator()
        {
            RuleFor(x => x.Name).NotEmpty().MaximumLength(150).WithMessage("Name is required (max 150 characters)");
            RuleFor(x => x.Category).NotEmpty().WithMessage("Category is required");
            RuleFor(x => x.ImageFile).NotEmpty().WithMessage("ImageFile is required");
            RuleFor(x => x.Price).GreaterThan(0).WithMessage("Price must be greater than 0");
            RuleForEach(x => x.Variants).ChildRules(v => v.RuleFor(x => x.Sku).NotEmpty());
        }
    }

	internal class CreateProductCommandHandler (IDocumentSession session)
		: ICommandHandler<CreateProductCommand, CreateProductResult>
	{
        public async Task<CreateProductResult> Handle(CreateProductCommand command, CancellationToken cancellationToken)
		{
			var product = new Product
			{
				Id = Guid.NewGuid(),
				Name = command.Name,
				Category = command.Category,
				Description = command.Description,
				ImageFile = command.ImageFile,
				Price = command.Price,
				Brand = command.Brand,
				Images = command.Images ?? [],
				Variants = command.Variants ?? [],
				IsActive = command.IsActive
			};
			CategoryTaxonomy.Apply(product);
			product.RefreshPrice(DateTime.UtcNow);

			session.Store(product);
			// Same transaction: Inventory opens a stock record when this is published
			session.PublishToOutbox(new ProductCreatedEvent { ProductId = product.Id, Name = product.Name, Price = product.Price });
			await session.SaveChangesAsync(cancellationToken);
			return new CreateProductResult(product.Id);
		}
	}
}
