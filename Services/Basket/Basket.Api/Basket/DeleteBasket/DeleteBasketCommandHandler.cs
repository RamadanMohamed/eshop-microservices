using Basket.Api.Basket.StoreBasket;
using Basket.Api.Data;
using BuildingBlocks.CQRS;
using FluentValidation;

namespace Basket.Api.Basket.DeleteBasket
{
	public record DeleteBasketCommand(string UserName) : ICommand<DeleteBasketResult>;
	public record DeleteBasketResult(bool IsSuccess);

	public class DeleteBasketCommandValidator : AbstractValidator<DeleteBasketCommand>
	{
		public DeleteBasketCommandValidator()
		{
			RuleFor(x => x.UserName).NotEmpty().WithMessage("UserName Is Required");

		}
	}
	public class DeleteBasketCommandHandler(IBasketRepository basketRepository, BuildingBlocks.Security.ICurrentUser currentUser)
		: ICommandHandler<DeleteBasketCommand, DeleteBasketResult>
	{
		public async Task<DeleteBasketResult> Handle(DeleteBasketCommand command, CancellationToken cancellationToken)
		{
			currentUser.EnsureCanAccess(command.UserName);
			await basketRepository.DeleteBasket(command.UserName, cancellationToken);
			return new DeleteBasketResult(true);
		}
	}
}
