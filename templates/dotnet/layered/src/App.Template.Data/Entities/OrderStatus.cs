using System.Text.Json.Serialization;

namespace App.Template.Data.Entities;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum OrderStatus
{
    Pending,
    Shipped,
    Cancelled,
}
