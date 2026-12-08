// Randevu formu: hizmete göre hekimleri, hekim ve güne göre boş saatleri getiriyor
$(function () {
    // Kullandığımız form alanları
    var $hizmet = $('#HizmetId');
    var $hekim = $('#VeterinerId');
    var $tarih = $('#Tarih');
    var $saat = $('#Saat');
    var $kutu = $('#bosSaatKutusu');

    // Seçilen hizmete göre hekim listesini yeniliyoruz
    function hekimleriGetir() {
        var oncekiSecim = $hekim.val();
        $.getJSON($hekim.data('url'), { hizmetId: $hizmet.val() }, function (liste) {
            $hekim.empty();
            if (liste.length === 0) {
                $hekim.append($('<option>', { value: '', text: 'Bu hizmeti veren hekim yok' }));
            }
            $.each(liste, function (_, h) {
                // text ile ekliyoruz ki isim HTML olarak yorumlanmasın
                $hekim.append($('<option>', { value: h.id, text: h.ad }));
            });
            // Önceki seçili hekim yeni listede varsa onu koruyoruz
            if (liste.some(function (h) { return h.id === oncekiSecim; })) {
                $hekim.val(oncekiSecim);
            }
            bosSaatleriGetir();
        });
    }

    // Seçili gün ve hekim için boş saatleri sunucudan istiyoruz
    function bosSaatleriGetir() {
        $kutu.empty();
        if (!$hizmet.val() || !$hekim.val() || !$tarih.val()) return;

        $.getJSON($kutu.data('url'), {
            hizmetId: $hizmet.val(), veterinerId: $hekim.val(), tarih: $tarih.val()
        }, function (saatler) {
            $kutu.empty();
            // Boş saat yoksa bilgi mesajı yazıyoruz
            if (saatler.length === 0) {
                $kutu.append($('<span>', { 'class': 'text-muted', text: 'Seçilen gün bu hekimde boş saat görünmüyor.' }));
                return;
            }
            $kutu.append($('<span>', { 'class': 'text-muted me-2', text: 'Boş saatlerden bazıları:' }));
            // Her saat için tıklayınca Saat alanını dolduran bir düğme
            $.each(saatler, function (_, s) {
                $('<button>', { type: 'button', 'class': 'btn btn-sm btn-outline-secondary me-1 mb-1', text: s })
                    .on('click', function () { $saat.val(s).trigger('change'); })
                    .appendTo($kutu);
            });
        });
    }

    // Değişiklik olaylarını bağlıyoruz
    $hizmet.on('change', hekimleriGetir);
    $hekim.on('change', bosSaatleriGetir);
    $tarih.on('change', bosSaatleriGetir);
    bosSaatleriGetir();
});
