// Randevu formu: hizmet değişince hekim listesini, gün/hekim seçilince boş saat önerilerini getirir.
// Bunlar sadece kolaylık; randevu kuralları sunucuda (RandevuService) kontrol edilir.
$(function () {
    var $hizmet = $('#HizmetId');
    var $hekim = $('#VeterinerId');
    var $tarih = $('#Tarih');
    var $saat = $('#Saat');
    var $kutu = $('#bosSaatKutusu');

    function hekimleriGetir() {
        var oncekiSecim = $hekim.val();
        $.getJSON($hekim.data('url'), { hizmetId: $hizmet.val() }, function (liste) {
            $hekim.empty();
            if (liste.length === 0) {
                $hekim.append($('<option>', { value: '', text: 'Bu hizmeti veren hekim yok' }));
            }
            $.each(liste, function (_, h) {
                // .text() kullanıyoruz: isim HTML olarak yorumlanmaz (XSS'e karşı)
                $hekim.append($('<option>', { value: h.id, text: h.ad }));
            });
            if (liste.some(function (h) { return h.id === oncekiSecim; })) {
                $hekim.val(oncekiSecim);
            }
            bosSaatleriGetir();
        });
    }

    function bosSaatleriGetir() {
        $kutu.empty();
        if (!$hizmet.val() || !$hekim.val() || !$tarih.val()) return;

        $.getJSON($kutu.data('url'), {
            hizmetId: $hizmet.val(), veterinerId: $hekim.val(), tarih: $tarih.val()
        }, function (saatler) {
            $kutu.empty();
            if (saatler.length === 0) {
                $kutu.append($('<span>', { 'class': 'text-muted', text: 'Seçilen gün bu hekimde boş saat görünmüyor.' }));
                return;
            }
            $kutu.append($('<span>', { 'class': 'text-muted me-2', text: 'Boş saatlerden bazıları:' }));
            $.each(saatler, function (_, s) {
                $('<button>', { type: 'button', 'class': 'btn btn-sm btn-outline-secondary me-1 mb-1', text: s })
                    .on('click', function () { $saat.val(s).trigger('change'); })
                    .appendTo($kutu);
            });
        });
    }

    $hizmet.on('change', hekimleriGetir);
    $hekim.on('change', bosSaatleriGetir);
    $tarih.on('change', bosSaatleriGetir);
    bosSaatleriGetir();
});
