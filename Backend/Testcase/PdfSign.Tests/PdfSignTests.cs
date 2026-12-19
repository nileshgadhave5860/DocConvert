using System.Security.Cryptography;
using System.Security.Cryptography.Pkcs;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.RegularExpressions;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;
using Signer = Backend.Tools.PdfSign.PdfSign;

namespace PdfSign.Tests;

public class PdfSignTests
{
    [Fact]
    public void SignWithCertificate_CreatesCryptographicallyValidSignature()
    {
        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest("CN=Test", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        byte[] pfx = certificate.Export(X509ContentType.Pfx, "test-password");
        byte[] result = new Signer().SignWithCertificate(Pdf(), pfx, "test-password");
        string text = Encoding.Latin1.GetString(result);
        Match range = Regex.Match(text, @"/ByteRange\s*\[\s*(\d+)\s+(\d+)\s+(\d+)\s+(\d+)\s*\]");
        Match contents = Regex.Match(text, @"/Contents\s*<([0-9A-Fa-f]+)>");
        Assert.True(range.Success && contents.Success);
        int[] values = range.Groups.Cast<Group>().Skip(1).Select(group => int.Parse(group.Value)).ToArray();
        byte[] signed = result.AsSpan(values[0], values[1]).ToArray()
            .Concat(result.AsSpan(values[2], values[3]).ToArray()).ToArray();
        var cms = new SignedCms(new ContentInfo(signed), detached: true);
        cms.Decode(Convert.FromHexString(contents.Groups[1].Value));
        cms.CheckSignature(verifySignatureOnly: true);
    }

    [Fact]
    public void SignWithCertificate_RejectsWrongPassword()
    {
        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest("CN=Test", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        Assert.Throws<ArgumentException>(() => new Signer().SignWithCertificate(Pdf(),
            certificate.Export(X509ContentType.Pfx, "correct"), "wrong"));
    }

    [Fact]
    public void AddSignatureImage_EmbedsImageInChosenPage()
    {
        byte[] image = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAIAAAACCAIAAAD91JpzAAAAE0lEQVR4nGP4z8DwnwGM/zMwAAAf7gP9NRsAMwAAAABJRU5ErkJggg==");
        byte[] output = new Signer().AddSignatureImage(Pdf(), image, 1);
        using var document = PdfReader.Open(new MemoryStream(output), PdfDocumentOpenMode.Import);
        Assert.Single(document.Pages);
        Assert.True(document.Pages[0].Resources.Elements.ContainsKey("/XObject"));
    }

    [Fact]
    public void AddSignatureImage_RejectsInvalidPage()
    {
        Assert.Throws<ArgumentException>(() => new Signer().AddSignatureImage(Pdf(), [1], 2));
    }

    [Fact]
    public void SignWithCertificate_RejectsCertificateWithoutPrivateKey()
    {
        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest("CN=Test", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        using var publicOnly = X509CertificateLoader.LoadCertificate(certificate.Export(X509ContentType.Cert));
        byte[] pfx = publicOnly.Export(X509ContentType.Pfx, "test-password");
        Assert.Throws<ArgumentException>(() => new Signer().SignWithCertificate(Pdf(), pfx, "test-password"));
    }

    private static byte[] Pdf()
    {
        using var pdf = new PdfDocument();
        pdf.AddPage();
        using var output = new MemoryStream();
        pdf.Save(output, false);
        return output.ToArray();
    }
}
