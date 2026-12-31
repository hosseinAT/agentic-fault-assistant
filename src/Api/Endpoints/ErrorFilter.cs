using AgenticFaultAssistant.Api.Application;
using AgenticFaultAssistant.Api.Domain;

namespace AgenticFaultAssistant.Api.Endpoints;

/// <summary>Turns expected application errors into problem details. Everything else stays a logged 500.</summary>
public sealed class ErrorFilter : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        try
        {
            return await next(context);
        }
        catch (ValidationException error)
        {
            return Results.ValidationProblem(error.Errors);
        }
        catch (IncidentStateException error)
        {
            return Results.Problem(statusCode: StatusCodes.Status409Conflict, title: error.Message);
        }
    }
}
