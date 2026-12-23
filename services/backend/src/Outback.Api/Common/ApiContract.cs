using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Outback.Api.Common;

/// <summary>
/// Puts into the OpenAPI document what the code already does but the framework cannot see: who may call an endpoint,
/// and which refusals it can answer with. Endpoints add only the refusals that are their own, such as 404 and 409.
/// </summary>
public static class ApiContract
{
    private const string Scheme = "bearer";

    public static IServiceCollection AddApiContract(this IServiceCollection services) => services.AddOpenApi(o =>
    {
        o.AddDocumentTransformer((document, _, _) =>
        {
            document.Info.Title = "Outback Ops API";
            document.Components ??= new OpenApiComponents();
            document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
            document.Components.SecuritySchemes[Scheme] = new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http, Scheme = "bearer", BearerFormat = "JWT",
                Description = "The token from /api/auth/login, /register or /microsoft.",
            };
            return Task.CompletedTask;
        });
        o.AddOperationTransformer((operation, context, _) =>
        {
            var rules = context.Description.ActionDescriptor.EndpointMetadata.OfType<IAuthorizeData>().ToList();
            if (rules.Count == 0) return Task.CompletedTask;
            operation.Security = [new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference(Scheme, context.Document)] = [] }];
            var permissions = rules.Select(r => r.Policy).OfType<string>().Distinct().Order(StringComparer.Ordinal).ToList();
            if (permissions.Count > 0) operation.Description = $"Needs {string.Join(" and ", permissions.Select(p => $"`{p}`"))}. {operation.Description}".TrimEnd();
            return Task.CompletedTask;
        });
    });

    /// <summary>Adds the refusals that follow from the endpoint itself: 400 with a body, 401 behind sign-in, 403 behind a permission.</summary>
    public static RouteGroupBuilder WithCommonRefusals(this RouteGroupBuilder group)
    {
        ((IEndpointConventionBuilder)group).Finally(endpoint =>
        {
            var rules = endpoint.Metadata.OfType<IAuthorizeData>().ToList();
            var described = endpoint.Metadata.OfType<IProducesResponseTypeMetadata>().Select(m => m.StatusCode).ToHashSet();
            void Add(int status)
            {
                if (described.Add(status))
                    endpoint.Metadata.Add(new ProducesResponseTypeMetadata(status, typeof(ProblemDetails), ["application/problem+json"]));
            }
            if (endpoint.Metadata.OfType<IAcceptsMetadata>().Any()) Add(400);
            if (rules.Count > 0) Add(401);
            if (rules.Any(r => r.Policy is not null)) Add(403);
        });
        return group;
    }

    /// <summary>Lists the actions of a workflow endpoint and who may take each, from the same table that enforces them.</summary>
    public static RouteHandlerBuilder WithSteps<T>(this RouteHandlerBuilder endpoint, IEnumerable<Step<T>> steps) where T : struct, Enum =>
        endpoint.WithDescription("Each action also needs its own permission: "
            + string.Join("; ", steps.Select(s => $"`{s.Action}` {string.Join(" or ", s.AnyOf.Select(p => $"`{p}`"))}")) + ".");
}
