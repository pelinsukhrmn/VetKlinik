// GelecekTarihOlamaz attribute'unun istemci tarafı.
// Sunucu input'a data-val-gelecektarih="mesaj" ve data-val-gelecektarih-bugun="2026-12-06" yazar.
(function ($) {
    // type="date" input'unun değeri her zaman yyyy-MM-dd biçimindedir;
    // bu biçimde metin karşılaştırması tarih karşılaştırmasıyla aynı sonucu verir.
    $.validator.addMethod('gelecektarih', function (value, element, bugun) {
        return this.optional(element) || value <= bugun;
    });

    $.validator.unobtrusive.adapters.add('gelecektarih', ['bugun'], function (options) {
        options.rules['gelecektarih'] = options.params.bugun;
        options.messages['gelecektarih'] = options.message;
    });
})(jQuery);
