// jQuery Validate varsayılan olarak "4,5" yazımını reddeder. Türkçe formlarda virgülü de kabul ediyoruz.
// Sunucu tarafında aynı iş OndalikModelBinder ile yapılır.
(function ($) {
    if (!$ || !$.validator) {
        return;
    }

    function sayiyaCevir(deger) {
        return parseFloat(String(deger).replace(",", "."));
    }

    $.validator.methods.number = function (deger, element) {
        return this.optional(element) || /^-?\d+(?:[.,]\d+)?$/.test(deger);
    };

    $.validator.methods.range = function (deger, element, aralik) {
        return this.optional(element) || (sayiyaCevir(deger) >= aralik[0] && sayiyaCevir(deger) <= aralik[1]);
    };
})(window.jQuery);
