using App.Template.Domain.Orders;
using FluentValidation;

namespace App.Template.Application.Orders.CreateOrder;

internal sealed class CreateOrderValidator : AbstractValidator<CreateOrderCommand>
{
    public CreateOrderValidator() =>
        RuleFor(c => c.CustomerName).NotEmpty().MaximumLength(Order.CustomerNameMaxLength);
}
