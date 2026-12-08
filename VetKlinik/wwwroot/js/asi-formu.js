// Aşı formu: şablon seçilince ad alanını gizleyip sonraki doz tarihini öneriyor
$(function () {
    // Formdaki alanları baştan seçip saklıyoruz
    var $sablon = $('#AsiSablonuId');
    var $adAlani = $('#asiAdiAlani');
    var $yapilma = $('#YapilmaTarihi');
    var $sonraki = $('#SonrakiDozTarihi');

    // Kullanıcı tarihi elle yazdıysa üzerine yazmıyoruz
    var otomatikDeger = null;
    var elleGirildi = $sonraki.val() !== '';

    // Alan değişince değerin otomatik önerimizden farklı olup olmadığına bakıyoruz
    $sonraki.on('input change', function () {
        var deger = $(this).val();
        elleGirildi = deger !== '' && deger !== otomatikDeger;
    });

    // yyyy-MM-dd tarihe gün ekleyip aynı biçimde döndürüyor
    function gunEkle(isoTarih, gun) {
        var p = isoTarih.split('-');
        // UTC ile hesaplıyoruz ki yaz saati yüzünden gün kaymasın
        var t = new Date(Date.UTC(+p[0], +p[1] - 1, +p[2] + gun));
        return t.toISOString().slice(0, 10);
    }

    // Şablon ya da yapılma tarihi değişince formu güncelliyor
    function guncelle() {
        var secili = $sablon.find('option:selected');
        var listedeYok = secili.val() === '';
        $adAlani.toggle(listedeYok);

        if (elleGirildi) return;

        // Şablonun tekrar aralığı varsa sonraki dozu hesaplıyoruz
        var gun = parseInt(secili.data('gun'), 10);
        var yapilma = $yapilma.val();
        otomatikDeger = (!listedeYok && gun > 0 && yapilma) ? gunEkle(yapilma, gun) : '';
        $sonraki.val(otomatikDeger);
    }

    // Olayları bağlayıp sayfa açılınca bir kez çalıştırıyoruz
    $sablon.on('change', guncelle);
    $yapilma.on('change', guncelle);
    guncelle();
});
