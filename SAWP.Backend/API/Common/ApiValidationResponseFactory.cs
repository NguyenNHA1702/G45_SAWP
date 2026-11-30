using System.Text.Json;
using Core.Constants;
using Core.DTOs;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace API.Common;

/// <summary>
/// Formats ASP.NET Core model-binding and JSON deserialization errors into user-friendly Vietnamese messages
/// without masking field-level errors behind a generic root body-parameter error.
/// </summary>
public static class ApiValidationResponseFactory
{
    public static IActionResult Create(ActionContext context)
    {
        var bodyParamNames = context.ActionDescriptor?.Parameters?
            .Where(p => p.BindingInfo?.BindingSource == BindingSource.Body && !string.IsNullOrWhiteSpace(p.Name))
            .Select(p => p.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase)
            ?? new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        bool hasFieldErrors = context.ModelState.Any(kv =>
            kv.Value?.Errors.Count > 0
            && !bodyParamNames.Contains(kv.Key));

        var errors = new List<string>();
        foreach (var (key, entry) in context.ModelState)
        {
            if (entry.Errors.Count == 0) continue;

            // When JSON deserialization fails on a nested property (e.g. $.grade), ASP.NET Core also marks
            // the non-nullable [FromBody] parameter (e.g. "request") as missing. Skip that redundant root error.
            if (hasFieldErrors && bodyParamNames.Contains(key))
            {
                continue;
            }

            foreach (var err in entry.Errors)
            {
                var fieldName = ResolveFieldName(key, err);
                var msg = err.ErrorMessage;

                if (msg.EndsWith("field is required.", StringComparison.OrdinalIgnoreCase))
                {
                    errors.Add(bodyParamNames.Contains(key)
                        ? "Dữ liệu gửi lên không được để trống."
                        : $"Trường '{fieldName}' là bắt buộc.");
                }
                else if (err.Exception != null
                    || string.IsNullOrWhiteSpace(msg)
                    || msg.Contains("Core.", StringComparison.Ordinal)
                    || msg.Contains("System.", StringComparison.Ordinal)
                    || msg.Contains("JSON value could not be converted", StringComparison.OrdinalIgnoreCase)
                    || msg.Contains("is not valid", StringComparison.OrdinalIgnoreCase)
                    || msg.Contains("too large", StringComparison.OrdinalIgnoreCase)
                    || msg.Contains("too small", StringComparison.OrdinalIgnoreCase)
                    || msg.Contains("invalid", StringComparison.OrdinalIgnoreCase))
                {
                    errors.Add($"Giá trị của trường '{fieldName}' không hợp lệ.");
                }
                else
                {
                    errors.Add(msg);
                }
            }
        }

        if (errors.Count == 0)
        {
            errors.Add("Dữ liệu gửi lên không hợp lệ.");
        }

        return new BadRequestObjectResult(ApiResponse<object>.Fail(SystemMessages.MSG01, errors.Distinct().ToList()));
    }

    private static string ResolveFieldName(string key, ModelError err)
    {
        var trimmed = string.IsNullOrWhiteSpace(key) ? string.Empty : key.TrimStart('$', '.');
        if (!string.IsNullOrWhiteSpace(trimmed))
        {
            return trimmed;
        }

        if (err.Exception is JsonException jex && !string.IsNullOrWhiteSpace(jex.Path))
        {
            var fromPath = jex.Path.TrimStart('$', '.');
            if (!string.IsNullOrWhiteSpace(fromPath))
            {
                return fromPath;
            }
        }

        return "Dữ liệu";
    }
}
