using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;
using System.Text;
using Security = Backend.Tools.PdfSecurity.PdfSecurity;

namespace PdfSecurity.Tests;

public class PdfSecurityTests
{
    [Fact]
    public void ProtectAndUnlock_RequirePasswordAndPreservePages()
    {
        var service = new Security();
        using var source = new PdfDocument();
        source.AddPage();
        source.AddPage();
        using var data = new MemoryStream();
        source.Save(data, false);

        byte[] protectedPdf = service.Protect(data.ToArray(), "test-password");
        Assert.Contains("/AESV3", Encoding.Latin1.GetString(protectedPdf));
        using (var encrypted = UglyToad.PdfPig.PdfDocument.Open(protectedPdf, new() { Password = "test-password" }))
            Assert.True(encrypted.IsEncrypted);
        Assert.ThrowsAny<Exception>(() => PdfReader.Open(new MemoryStream(protectedPdf), "wrong", PdfDocumentOpenMode.Modify));
        Assert.Throws<ArgumentException>(() => service.Unlock(protectedPdf, "wrong"));
        using (var locked = PdfReader.Open(new MemoryStream(protectedPdf), "test-password", PdfDocumentOpenMode.Import))
        {
            Assert.Equal(2, locked.PageCount);
        }

        byte[] unlocked = service.Unlock(protectedPdf, "test-password");
        using var opened = PdfReader.Open(new MemoryStream(unlocked), PdfDocumentOpenMode.Modify);
        Assert.False(opened.SecuritySettings.IsEncrypted);
        Assert.Equal(2, opened.PageCount);
        Assert.Throws<ArgumentException>(() => service.Unlock(unlocked, "test-password"));
    }

    [Fact]
    public void Protect_RejectsEmptyPassword()
    {
        Assert.Throws<ArgumentException>(() => new Security().Protect([1], ""));
    }

    [Fact]
    public void Unlock_RequiresOwnerPasswordWhenDifferent()
    {
        using var source = new PdfDocument();
        source.AddPage();
        source.SecuritySettings.UserPassword = "reader";
        source.SecuritySettings.OwnerPassword = "owner";
        using var buffer = new MemoryStream();
        source.Save(buffer, false);

        var service = new Security();
        Assert.Throws<ArgumentException>(() => service.Unlock(buffer.ToArray(), "reader"));
        byte[] result = service.Unlock(buffer.ToArray(), "owner");
        using var document = PdfReader.Open(new MemoryStream(result), PdfDocumentOpenMode.Modify);
        Assert.Equal(1, document.PageCount);
    }
}
