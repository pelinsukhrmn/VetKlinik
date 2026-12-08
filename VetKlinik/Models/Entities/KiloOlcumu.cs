using System.ComponentModel.DataAnnotations;

namespace VetKlinik.Models.Entities;

// Hayvanın kilo geçmişi, grafikte bu kayıtlar kullanılıyor
public class KiloOlcumu
{
    public int Id { get; set; }

    public int EvcilHayvanId { get; set; }
    public EvcilHayvan? EvcilHayvan { get; set; }

    public DateOnly OlcumTarihi { get; set; }

    [Range(typeof(decimal), "0.01", "500")]
    public decimal Kilo { get; set; }

    // Muayenede ölçüldüyse hangi randevuda alındığı
    public int? RandevuId { get; set; }
    public Randevu? Randevu { get; set; }
}