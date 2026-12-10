using Microsoft.AspNetCore.Mvc;

namespace DynamicForecastHub.Api.Security;

public static class UploadFileValidator
{
    public static IActionResult? Validate(IFormFile? file, params string[] allowedExtensions)
    {
        if (file is null || file.Length <= 0)
            return new BadRequestObjectResult(new { message = "A non-empty file is required." });

        var name = Path.GetFileName(file.FileName);
        if (string.IsNullOrWhiteSpace(name))
            return new BadRequestObjectResult(new { message = "Invalid file name." });

        var ext = Path.GetExtension(name);
        if (allowedExtensions.Length > 0
            && !allowedExtensions.Any(a => ext.Equals(a, StringComparison.OrdinalIgnoreCase)))
        {
            return new BadRequestObjectResult(new
            {
                message = $"Allowed file types: {string.Join(", ", allowedExtensions)}",
            });
        }

        Span<byte> header = stackalloc byte[8];
        using var stream = file.OpenReadStream();
        var read = stream.Read(header);
        if (read <= 0)
            return new BadRequestObjectResult(new { message = "File appears empty." });

        if (ext.Equals(".xlsx", StringComparison.OrdinalIgnoreCase))
        {
            if (read < 2 || header[0] != 0x50 || header[1] != 0x4B)
                return new BadRequestObjectResult(new { message = "File is not a valid .xlsx workbook." });
        }
        else if (ext.Equals(".csv", StringComparison.OrdinalIgnoreCase))
        {
            if (read >= 2 && header[0] == 0x50 && header[1] == 0x4B)
                return new BadRequestObjectResult(new { message = "File is not a valid .csv." });
            var sample = header[..read];
            var control = 0;
            foreach (var b in sample)
            {
                if (b is 0 or (> 0 and < 9) or 11 or 12 or (> 13 and < 32))
                    control++;
            }
            if (control > sample.Length / 2)
                return new BadRequestObjectResult(new { message = "File does not look like text CSV." });
        }

        return null;
    }
}
