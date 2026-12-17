using App.Template.Data.Entities;
using FluentValidation;

namespace App.Template.Business.Orders;

internal sealed class CreateOrderRequestValidator : AbstractValidator<CreateOrderRequest>
{
    public CreateOrderRequestValidator() =>
        RuleFor(r => r.CustomerName).NotEmpty().MaximumLength(Order.CustomerNameMaxLength);
}
