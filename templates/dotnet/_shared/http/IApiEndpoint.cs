using Microsoft.AspNetCore.Routing;

namespace HttpNamespace;

/// <summary>Maps one or more routes. Implementations are discovered by assembly.</summary>
public interface IApiEndpoint
{
    void MapEndpoint(IEndpointRouteBuilder app);
}
