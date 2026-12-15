using Microsoft.AspNetCore.Mvc;

namespace _bk12;

public static class AjaxFormResponse
{
    public static bool IsAjax(HttpRequest request) =>
        string.Equals(request.Headers["X-Requested-With"], "XMLHttpRequest", StringComparison.OrdinalIgnoreCase);

    public static IActionResult ValidationFailure(Controller controller, string fallbackMessage = "Please correct the highlighted information.")
    {
        var errors = controller.ModelState
            .Where(entry => entry.Value?.Errors.Count > 0)
            .ToDictionary(
                entry => entry.Key,
                entry => entry.Value!.Errors.Select(error => error.ErrorMessage).ToArray());
        var message = errors.Values.SelectMany(values => values).FirstOrDefault(value => !string.IsNullOrWhiteSpace(value))
            ?? fallbackMessage;

        return controller.BadRequest(new { success = false, message, errors });
    }

    public static IActionResult Failure(Controller controller, string message) =>
        controller.BadRequest(new { success = false, message });

    public static IActionResult Success(Controller controller, string message, string? redirectUrl = null, bool reload = false) =>
        controller.Json(new { success = true, message, redirectUrl, reload });
}
