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