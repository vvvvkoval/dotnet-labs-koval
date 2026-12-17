
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Shop.Api.Errors;

public class AppExceptionHandler : IExceptionHandler
{
    private readonly IProblemDetailsService _problemDetailsService;
    private readonly ILogger<AppExceptionHandler> _logger;

    public AppExceptionHandler(
        IProblemDetailsService problemDetailsService,
        ILogger<AppExceptionHandler> logger)
    {
        _problemDetailsService = problemDetailsService;
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken ct)
    {
        var (status, title) = exception switch
        {
            NotFoundException => (404, "Запис не знайдено"),
            ForbiddenException => (403, "Доступ заборонено"),
            ConflictException => (409, "Конфлікт даних"),
            BusinessRuleException => (422, "Порушено бізнес-правило"),
            _ => (500, "Внутрішня помилка сервера")
        };

        if (status == 500)
        {
            _logger.LogError(exception, "Помилка сервера");
        }
        else
        {
            _logger.LogWarning(
                "{Status}: {Message}",
                status,
                exception.Message);
        }

        httpContext.Response.StatusCode = status;

        return await _problemDetailsService.TryWriteAsync(
            new ProblemDetailsContext
            {
                HttpContext = httpContext,
                Exception = exception,
                ProblemDetails = new ProblemDetails
                {
                    Status = status,
                    Title = title,
                    Detail = status == 500
                        ? null
                        : exception.Message
                }
            });
    }
}
