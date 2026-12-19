using System.Diagnostics;

namespace Backend.Tools.OfficeToPdf;

public sealed class OfficeToPdfConvert(string executablePath)
{
    public Task<byte[]> ConvertAsync(byte[] document, string extension, string filter,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (document.Length == 0) throw new ArgumentException("Document cannot be empty.", nameof(document));
        if (extension is not (".doc" or ".docx" or ".ppt" or ".pptx" or ".xls" or ".xlsx"))
            throw new ArgumentException("Unsupported Office document extension.", nameof(extension));
        if (filter is not ("writer_pdf_Export" or "impress_pdf_Export" or "calc_pdf_Export"))
            throw new ArgumentException("Unsupported PDF export filter.", nameof(filter));
        return RunAsync(document, extension, ".pdf", "pdf:" + filter, cancellationToken);
    }

    public Task<byte[]> ConvertPresentationAsync(byte[] presentation, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(presentation);
        if (presentation.Length == 0) throw new ArgumentException("Presentation cannot be empty.", nameof(presentation));
        return RunAsync(presentation, ".odp", ".pptx", "pptx:Impress MS PowerPoint 2007 XML", cancellationToken);
    }

    private async Task<byte[]> RunAsync(byte[] document, string extension, string outputExtension,
        string exportFilter, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(executablePath);

        string directory = Path.Combine(Path.GetTempPath(), "paperkit-office", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            string input = Path.Combine(directory, "input" + extension);
            string output = Path.Combine(directory, "input" + outputExtension);
            string profile = Path.Combine(directory, "profile");
            await File.WriteAllBytesAsync(input, document, cancellationToken);

            var startInfo = new ProcessStartInfo(executablePath)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            startInfo.ArgumentList.Add("-env:UserInstallation=" + new Uri(profile + Path.DirectorySeparatorChar).AbsoluteUri);
            startInfo.ArgumentList.Add("--headless");
            startInfo.ArgumentList.Add("--norestore");
            startInfo.ArgumentList.Add("--convert-to");
            startInfo.ArgumentList.Add(exportFilter);
            startInfo.ArgumentList.Add("--outdir");
            startInfo.ArgumentList.Add(directory);
            startInfo.ArgumentList.Add(input);

            using var process = Process.Start(startInfo) ?? throw new InvalidOperationException("Could not start LibreOffice.");
            Task<string> standardOutput = process.StandardOutput.ReadToEndAsync();
            Task<string> standardError = process.StandardError.ReadToEndAsync();
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromMinutes(2));
            try
            {
                await process.WaitForExitAsync(timeout.Token);
            }
            catch (OperationCanceledException)
            {
                if (!process.HasExited)
                {
                    process.Kill(entireProcessTree: true);
                    await process.WaitForExitAsync(CancellationToken.None);
                }
                cancellationToken.ThrowIfCancellationRequested();
                throw new TimeoutException("LibreOffice conversion timed out.");
            }

            string stdout = await standardOutput;
            string stderr = await standardError;
            if (process.ExitCode != 0 || !File.Exists(output))
                throw new InvalidOperationException($"LibreOffice conversion failed: {stderr} {stdout}".Trim());

            byte[] result = await File.ReadAllBytesAsync(output, cancellationToken);
            if (outputExtension == ".pdf" ? !result.AsSpan().StartsWith("%PDF-"u8) :
                !result.AsSpan().StartsWith("PK\u0003\u0004"u8))
                throw new InvalidOperationException("LibreOffice did not produce a valid output file.");
            return result;
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
