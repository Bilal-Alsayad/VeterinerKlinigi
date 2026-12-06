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
        // En fazla 2 ondalık basamak; binlik ayracı yok (sunucudaki kuralla aynı).
        return this.optional(element) || /^-?\d+(?:[.,]\d{1,2})?$/.test(String(deger).trim());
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

    // "Bu alan, diğer alandan sonra olmalı": aşı tarihleri ([DahaSonraOlmali]) ve saat aralıkları (açılış/kapanış,
    // müsaitlik başlangıç/bitiş). Diğer alan boşsa veya gün "Kapalı" işaretliyse kural uygulanmaz.
    function kiyaslanacak(metin) {
        // Saatler "09:00" ya da "09:00:00.000" gelebilir; sadece SS:dd kısmı karşılaştırılır.
        return /^\d\d:\d\d/.test(metin) ? metin.substring(0, 5) : metin;
    }

    $.validator.addMethod("dahasonra", function (deger, element, ayar) {
        var diger = ayar.diger.val();
        if (ayar.kapali.is(":checked") || this.optional(element) || !diger) {
            return true;
        }
        return kiyaslanacak(deger) > kiyaslanacak(diger);
    });

    if ($.validator.unobtrusive) {
        $.validator.unobtrusive.adapters.addBool("gelecektarih");
        $.validator.unobtrusive.adapters.add("dahasonra", ["diger", "kapali"], function (options) {
            var ad = options.element.name;
            var onek = ad.substring(0, ad.lastIndexOf(".") + 1);
            function alan(isim) {
                return isim ? $(options.form).find(":input[name='" + onek + isim + "']").not("[type='hidden']") : $();
            }
            options.rules["dahasonra"] = { diger: alan(options.params.diger), kapali: alan(options.params.kapali) };
            options.messages["dahasonra"] = options.message;
        });
    }
})(window.jQuery);
