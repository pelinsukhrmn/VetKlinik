namespace VetKlinik.Services;

// Randevu formundan gelen bilgiler
public record RandevuIstegi(
    int EvcilHayvanId,
    int HizmetId,
    int VeterinerId,
    DateTime Baslangic,
    string? SahipNotu);

// Listelenen boş bir randevu saati
public record BosSaat(
    int VeterinerId,
    string VeterinerAdi,
    DateTime Baslangic,
    DateTime Bitis);

// Hekimin muayene sonunda girdiği bilgiler, kilo isteğe bağlı
public record MuayeneNotuIstegi(
    string Bulgular,
    string? Tedavi,
    decimal? Kilo);
