using App.Template.Modules.Orders.Domain;
using FluentValidation;

namespace App.Template.Modules.Orders.Features.CreateOrder;

internal sealed class CreateOrderValidator : AbstractValidator<CreateOrderCommand>
{
    public CreateOrderValidator() =>
        RuleFor(c => c.CustomerName).NotEmpty().MaximumLength(Order.CustomerNameMaxLength);
}
