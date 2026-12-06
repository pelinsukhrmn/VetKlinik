namespace VetKlinik.Services;

public record RandevuIstegi(
    int EvcilHayvanId,
    int HizmetId,
    int VeterinerId,
    DateTime Baslangic,
    string? SahipNotu);

public record BosSaat(
    int VeterinerId,
    string VeterinerAdi,
    DateTime Baslangic,
    DateTime Bitis);

// Hekimin muayene sonunda girdiği bilgiler. Kilo isteğe bağlıdır.
public record MuayeneNotuIstegi(
    string Bulgular,
    string? Tedavi,
    decimal? Kilo);
