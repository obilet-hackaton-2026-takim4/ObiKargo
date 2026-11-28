using Microsoft.AspNetCore.Mvc;

namespace ObiKargo.Api.Infrastructure.Errors;

/// <summary>
/// Gives the framework's English problem titles a Turkish wording. Titles that an action set itself are kept:
/// only the defaults the framework produces are replaced.
/// </summary>
public static class TurkishProblemDetails
{
    public const string ValidationTitle = "Girdiğiniz bilgilerde hatalar var.";
    public const string ValidationDetail = "Lütfen işaretli alanları düzeltip tekrar deneyin.";

    private static readonly Dictionary<int, string> StatusTitles = new()
    {
        [StatusCodes.Status401Unauthorized] = "Bu işlem için giriş yapmanız gerekiyor.",
        [StatusCodes.Status403Forbidden] = "Bu işlem için yetkiniz yok.",
        [StatusCodes.Status404NotFound] = "İstediğiniz kaynak bulunamadı.",
    };

    private static readonly string[] FrameworkTitles =
    [
        "One or more validation errors occurred.",
        "An error occurred while processing your request.",
        .. StatusTitles.Keys.Select(code => Microsoft.AspNetCore.WebUtilities.ReasonPhrases.GetReasonPhrase(code)),
    ];

    public static void Customize(ProblemDetailsContext context)
    {
        var problem = context.ProblemDetails;
        var hasFieldErrors = problem is ValidationProblemDetails { Errors.Count: > 0 } || problem.Extensions.ContainsKey("errors");

        if (hasFieldErrors)
        {
            problem.Detail ??= ValidationDetail;
        }

        if (problem.Title is not null && FrameworkTitles.Contains(problem.Title))
        {
            problem.Title = hasFieldErrors
                ? ValidationTitle
                : StatusTitles.GetValueOrDefault(problem.Status ?? 0, "Beklenmeyen bir hata oluştu.");
        }
    }
}
