namespace VetKlinik.Services;

// Servisler exception yerine mesajlı bir sonuç döndürüyor
public class IslemSonucu<T>
{
    public bool Basarili { get; private init; }
    public string? Hata { get; private init; }
    public T? Veri { get; private init; }

    // Başarılı ve başarısız sonuç oluşturma kısayolları
    public static IslemSonucu<T> Tamam(T veri) => new() { Basarili = true, Veri = veri };
    public static IslemSonucu<T> Basarisiz(string hata) => new() { Basarili = false, Hata = hata };
}