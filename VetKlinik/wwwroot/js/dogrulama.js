// GelecekTarihOlamaz attribute'unun istemci tarafı karşılığı
(function ($) {
    // yyyy-MM-dd biçiminde metin karşılaştırması tarih karşılaştırması gibi çalışıyor
    $.validator.addMethod('gelecektarih', function (value, element, bugun) {
        return this.optional(element) || value <= bugun;
    });

    // Sunucunun yazdığı data-val-gelecektarih özniteliklerini kurala bağlıyoruz
    $.validator.unobtrusive.adapters.add('gelecektarih', ['bugun'], function (options) {
        options.rules['gelecektarih'] = options.params.bugun;
        options.messages['gelecektarih'] = options.message;
    });
})(jQuery);
