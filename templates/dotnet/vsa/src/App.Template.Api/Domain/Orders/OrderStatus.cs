using System.Text.Json.Serialization;

namespace App.Template.Api.Domain.Orders;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum OrderStatus
{
    Pending,
    Shipped,
    Cancelled,
}
