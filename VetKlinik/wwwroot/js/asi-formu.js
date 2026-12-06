// Aşı formu: şablon seçilince ad alanını gizler ve sonraki doz tarihini önerir.
// Sadece kolaylık içindir; aynı hesap sunucuda da yapılır (AsiKayitlariController.FormuEntityeAktar).
$(function () {
    var $sablon = $('#AsiSablonuId');
    var $adAlani = $('#asiAdiAlani');
    var $yapilma = $('#YapilmaTarihi');
    var $sonraki = $('#SonrakiDozTarihi');

    // Kullanıcı sonraki doz tarihini kendisi yazdıysa üzerine yazmıyoruz.
    // Düzenleme sayfasında alan dolu gelirse o da "elle girilmiş" sayılır.
    var otomatikDeger = null;
    var elleGirildi = $sonraki.val() !== '';

    $sonraki.on('input change', function () {
        var deger = $(this).val();
        elleGirildi = deger !== '' && deger !== otomatikDeger;
    });

    function gunEkle(isoTarih, gun) {
        var p = isoTarih.split('-');
        // Date.UTC: yerel saat dilimi ve yaz saati yüzünden bir gün kayması olmasın
        var t = new Date(Date.UTC(+p[0], +p[1] - 1, +p[2] + gun));
        return t.toISOString().slice(0, 10);
    }

    function guncelle() {
        var secili = $sablon.find('option:selected');
        var listedeYok = secili.val() === '';
        $adAlani.toggle(listedeYok);

        if (elleGirildi) return;

        var gun = parseInt(secili.data('gun'), 10);
        var yapilma = $yapilma.val();
        otomatikDeger = (!listedeYok && gun > 0 && yapilma) ? gunEkle(yapilma, gun) : '';
        $sonraki.val(otomatikDeger);
    }

    $sablon.on('change', guncelle);
    $yapilma.on('change', guncelle);
    guncelle();
});
