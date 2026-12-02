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

    // Range sınırları da "0,01" gibi virgüllü gelebilir (tr-TR), bu yüzden onları da çeviriyoruz.
    $.validator.methods.range = function (deger, element, aralik) {
        return this.optional(element) ||
            (sayiyaCevir(deger) >= sayiyaCevir(aralik[0]) && sayiyaCevir(deger) <= sayiyaCevir(aralik[1]));
    };

    // [GelecekTarihOlamaz]: <input type="date"> değeri "yyyy-MM-dd" olduğu için metin olarak kıyaslanabilir.
    $.validator.addMethod("gelecektarih", function (deger, element) {
        if (this.optional(element)) {
            return true;
        }
        var bugun = new Date();
        var bugunMetni = bugun.getFullYear() + "-" +
            String(bugun.getMonth() + 1).padStart(2, "0") + "-" +
            String(bugun.getDate()).padStart(2, "0");
        return deger <= bugunMetni;
    });

    // [DahaSonraOlmali]: bu tarih, diğer alandaki tarihten büyük olmalı. Diğer alan boşsa kural uygulanmaz.
    $.validator.addMethod("dahasonra", function (deger, element, digerAlan) {
        var diger = $(digerAlan).val();
        if (this.optional(element) || !diger) {
            return true;
        }
        return deger > diger;
    });

    if ($.validator.unobtrusive) {
        $.validator.unobtrusive.adapters.addBool("gelecektarih");
        $.validator.unobtrusive.adapters.add("dahasonra", ["diger"], function (options) {
            var ad = options.element.name;
            var onek = ad.substring(0, ad.lastIndexOf(".") + 1);
            options.rules["dahasonra"] = $(options.form).find(":input[name='" + onek + options.params.diger + "']");
            options.messages["dahasonra"] = options.message;
        });
    }
})(window.jQuery);
