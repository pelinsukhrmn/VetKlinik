namespace VetKlinik.Areas.Admin.Models;

// Admin panelindeki sayı kartlarının verileri
public class PanelOzetModel
{
    public int BekleyenRandevu { get; set; }
    public int BugunkuRandevu { get; set; }
    public int HekimSayisi { get; set; }
    public int AktifHizmetSayisi { get; set; }
}