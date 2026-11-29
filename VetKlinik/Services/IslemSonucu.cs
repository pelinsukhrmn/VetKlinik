namespace VetKlinik.Services;

// Servis metotları hata durumunda exception fırlatmak yerine,
// kullanıcıya gösterilebilecek bir mesajla birlikte sonuç döndürür.
public class IslemSonucu<T>
{
    public bool Basarili { get; private init; }
    public string? Hata { get; private init; }
    public T? Veri { get; private init; }

    public static IslemSonucu<T> Tamam(T veri) => new() { Basarili = true, Veri = veri };
    public static IslemSonucu<T> Basarisiz(string hata) => new() { Basarili = false, Hata = hata };
}