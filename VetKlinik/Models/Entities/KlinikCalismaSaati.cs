namespace VetKlinik.Models.Entities;

// Kliniğin haftanın her günü için açılış ve kapanış saati
public class KlinikCalismaSaati
{
    public int Id { get; set; }
    public DayOfWeek Gun { get; set; }
    public TimeOnly AcilisSaati { get; set; }
    public TimeOnly KapanisSaati { get; set; }
    public bool KapaliMi { get; set; }
}