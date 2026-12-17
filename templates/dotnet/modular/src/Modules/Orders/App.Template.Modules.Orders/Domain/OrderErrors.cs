using App.Template.SharedKernel.Results;

namespace App.Template.Modules.Orders.Domain;

internal static class OrderErrors
{
    public static readonly Error AlreadyShipped =
        new("Orders.AlreadyShipped", "The order was already shipped.", ErrorType.Conflict);

    public static readonly Error AlreadyCancelled =
        new("Orders.AlreadyCancelled", "The order was already cancelled.", ErrorType.Conflict);

    public static Error NotFound(Guid id) =>
        new("Orders.NotFound", $"Order '{id}' was not found.", ErrorType.NotFound);
}
