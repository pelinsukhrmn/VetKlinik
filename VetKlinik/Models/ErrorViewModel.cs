namespace VetKlinik.Models;

public class ErrorViewModel
{
    public string? RequestId { get; set; }

    // İstek kimliği varsa hata sayfasında gösteriliyor
    public bool ShowRequestId => !string.IsNullOrEmpty(RequestId);
}
