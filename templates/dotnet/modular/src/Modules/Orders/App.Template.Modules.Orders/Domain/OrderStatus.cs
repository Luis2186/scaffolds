using System.Text.Json.Serialization;

namespace App.Template.Modules.Orders.Domain;

[JsonConverter(typeof(JsonStringEnumConverter))]
internal enum OrderStatus
{
    Pending,
    Shipped,
    Cancelled,
}
