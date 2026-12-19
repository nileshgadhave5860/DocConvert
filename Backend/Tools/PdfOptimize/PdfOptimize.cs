using System.ComponentModel;
using System.Diagnostics;

namespace Backend.Tools.PdfOptimize;

public sealed class PdfOptimize(string executablePath) : IPdfOptimize
{
    private readonly SemaphoreSlim slots = new(2);
    public Task<byte[]> CompressAsync(byte[] pdf, CancellationToken cancellationToken) =>
        ProcessAsync(pdf, true, cancellationToken);

    public Task<byte[]> RepairAsync(byte[] pdf, CancellationToken cancellationToken) =>
        ProcessAsync(pdf, false, cancellationToken);

    private async Task<byte[]> ProcessAsync(byte[] pdf, bool compress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pdf);
        if (pdf.Length == 0) throw new ArgumentException("A non-empty PDF is required.");
        await slots.WaitAsync(cancellationToken);
        try { return await RunDocumentAsync(pdf, compress, cancellationToken); }
        finally { slots.Release(); }
    }

    private async Task<byte[]> RunDocumentAsync(byte[] pdf, bool compress, CancellationToken cancellationToken)
    {
        string directory = Path.Combine(Path.GetTempPath(), "paperkit-qpdf", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            string input = Path.Combine(directory, "input.pdf");
            string output = Path.Combine(directory, "output.pdf");
            await File.WriteAllBytesAsync(input, pdf, cancellationToken);
            int encryptionStatus = await RunAsync(["--is-encrypted", input], cancellationToken);
            if (encryptionStatus == 0) throw new ArgumentException("Unlock the PDF before processing it.");
            if (encryptionStatus != 2) throw new ArgumentException("The PDF could not be processed.");
            var args = new List<string> { "--password=" };
            if (compress) args.AddRange(["--object-streams=generate", "--compress-streams=y", "--recompress-flate", "--compression-level=9"]);
            args.Add(input);
            args.Add(output);
            int exit = await RunAsync(args, cancellationToken);
            if ((exit != 0 && exit != 3) || !File.Exists(output))
                throw new ArgumentException("The PDF could not be processed. It may be invalid or password-protected.");
            int check = await RunAsync(["--check", "--password=", output], cancellationToken);
            if (check != 0)
                throw new ArgumentException("The PDF could not be repaired into a valid document.");
            byte[] result = await File.ReadAllBytesAsync(output, cancellationToken);
            if (!result.AsSpan().StartsWith("%PDF-"u8))
                throw new InvalidOperationException("The PDF processor produced an invalid file.");
            if (compress && result.Length >= pdf.Length)
                throw new ArgumentException("This PDF could not be made smaller without changing its content.");
            return result;
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private async Task<int> RunAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        var startInfo = new ProcessStartInfo(executablePath)
        {
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = true
        };
        foreach (string argument in arguments) startInfo.ArgumentList.Add(argument);
        Process process;
        try { process = Process.Start(startInfo) ?? throw new InvalidOperationException("Could not start qpdf."); }
        catch (Win32Exception exception) { throw new InvalidOperationException("The qpdf executable is unavailable.", exception); }
        using (process)
        {
            process.StandardInput.Close();
            Task<string> stdout = process.StandardOutput.ReadToEndAsync();
            Task<string> stderr = process.StandardError.ReadToEndAsync();
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromMinutes(2));
            try { await process.WaitForExitAsync(timeout.Token); }
            catch (OperationCanceledException)
            {
                if (!process.HasExited)
                {
                    process.Kill(entireProcessTree: true);
                    await process.WaitForExitAsync(CancellationToken.None);
                }
                cancellationToken.ThrowIfCancellationRequested();
                throw new TimeoutException("PDF processing timed out.");
            }
            await stdout;
            await stderr;
            return process.ExitCode;
        }
    }
}
