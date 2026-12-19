namespace Backend.Tools.PdfToWord.Contracts;

public interface IPdfToWordConvert
{
    byte[] Convert(byte[] pdf);
}
