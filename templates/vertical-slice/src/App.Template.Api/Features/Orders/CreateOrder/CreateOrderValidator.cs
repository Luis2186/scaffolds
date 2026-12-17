using App.Template.Api.Domain.Orders;
using FluentValidation;

namespace App.Template.Api.Features.Orders.CreateOrder;

internal sealed class CreateOrderValidator : AbstractValidator<CreateOrderCommand>
{
    public CreateOrderValidator() =>
        RuleFor(c => c.CustomerName).NotEmpty().MaximumLength(Order.CustomerNameMaxLength);
}
