// Randevu formu (jQuery + AJAX): klinik -> hizmetler, hizmet + hayvan + tarih -> hekimlerin boş saat düğmeleri.
// Veri /api/klinikler/{id}/hizmetler ve /api/hizmetler/{id}/uygun-hekimler uçlarından gelir.
// Seçilen hekim ve saat gizli alanlara yazılır; asıl doğrulama sunucuda RandevuService içindedir.
(function ($) {
    var $form = $("#randevu-formu");
    if (!$form.length) {
        return;
    }

    var apiHizmetler = $form.data("api-hizmetler");
    var apiSaatler = $form.data("api-saatler");
    var $klinik = $("#KlinikId");
    var $hayvan = $("#EvcilHayvanId");
    var $tarih = $("#Tarih");
    var $hizmetId = $("#HizmetId");
    var $vetId = $("#VeterinerId");
    var $saat = $("#Saat");
    var $hizmetListesi = $("#hizmet-listesi");
    var $saatAlani = $("#saat-alani");

    // İlk açılışta (hata sonrası veya düzenleme) önceki seçimleri geri yüklemek için.
    var ilkHizmet = String($form.data("sec-hizmet") || "");
    var ilkVet = String($form.data("sec-vet") || "");
    var ilkSaat = String($form.data("sec-saat") || "");
    var ilkYukleme = true;
    var hizmetler = {};

    function para(sayi) {
        return Number(sayi).toLocaleString("tr-TR", { style: "currency", currency: "TRY" });
    }

    function mesaj($kutu, metin, sinif) {
        $kutu.empty().append($("<div>").addClass(sinif || "text-secondary small").text(metin));
    }

    function hataMetni(xhr) {
        if (xhr.status === 401) {
            return "Oturumunuz kapanmış. Lütfen tekrar giriş yapın.";
        }
        var detay = xhr.responseJSON && (xhr.responseJSON.detail || xhr.responseJSON.title);
        return detay || "Beklenmeyen bir hata oluştu. Lütfen tekrar deneyin.";
    }

    function ozetiGuncelle(vetAd) {
        var h = hizmetler[$hizmetId.val()];
        $("#ozet-hizmet").text(h ? h.ad + " (" + h.sureDakika + " dk)" : "-");
        $("#ozet-ucret").text(h ? para(h.ucret) : "-");
        $("#ozet-saat").text(vetAd && $saat.val() ? vetAd + " · " + $saat.val() : "-");
    }

    // Gizli alandaki hata mesajı, seçim yapılınca kaybolsun.
    function yenidenDogrula($alan) {
        var dogrulayici = $form.data("validator");
        if (dogrulayici && dogrulayici.submitted[$alan.attr("name")] !== undefined) {
            $alan.valid();
        }
    }

    // jQuery Validate gizli alanları varsayılan olarak atlar; hizmet/hekim/saat gizli alanlarda olduğu için açıyoruz.
    $(function () {
        var dogrulayici = $form.data("validator");
        if (dogrulayici) {
            dogrulayici.settings.ignore = "";
        }
    });

    function hizmetSec(id) {
        $hizmetId.val(id);
        yenidenDogrula($hizmetId);
        $hizmetListesi.find(".vk-select-card").each(function () {
            $(this).toggleClass("selected", String($(this).data("id")) === String(id));
        });
        ozetiGuncelle();
    }

    function hizmetleriYukle() {
        var klinikId = $klinik.val();
        $hizmetId.val("");
        hizmetler = {};
        if (!klinikId) {
            mesaj($hizmetListesi, "Önce bir klinik seçin.");
            saatleriTemizle();
            return;
        }

        mesaj($hizmetListesi, "Hizmetler yükleniyor...");
        $.getJSON(apiHizmetler.replace("__id__", klinikId))
            .done(function (liste) {
                $hizmetListesi.empty();
                if (!liste.length) {
                    mesaj($hizmetListesi, "Bu klinikte aktif hizmet yok.");
                    return;
                }

                $.each(liste, function (_, h) {
                    hizmetler[h.id] = h;
                    var $kart = $("<button type='button' class='vk-select-card h-100'>").data("id", h.id)
                        .append($("<div class='fw-semibold mb-1'>").text(h.ad))
                        .append($("<div class='d-flex align-items-center justify-content-between small mt-2'>")
                            .append($("<span class='vk-badge vk-badge-iptal vk-tabular'>").text(h.sureDakika + " dk"))
                            .append($("<span class='fw-semibold text-primary vk-tabular'>").text(para(h.ucret))));
                    $hizmetListesi.append($("<div class='col-md-6 col-xl-4'>").append($kart));
                });

                if (ilkYukleme && ilkHizmet && hizmetler[ilkHizmet]) {
                    hizmetSec(ilkHizmet);
                    saatleriYukle();
                }
                // Geri yüklenecek bir seçim yoksa ilk yükleme bitmiştir (varsa saat araması bitirir).
                if (!(ilkHizmet && hizmetler[ilkHizmet])) {
                    ilkYukleme = false;
                }
            })
            .fail(function (xhr) { mesaj($hizmetListesi, hataMetni(xhr), "text-danger small"); });
    }

    function saatleriTemizle() {
        $vetId.val("");
        $saat.val("");
        mesaj($saatAlani, "Hizmet, hayvan ve tarih seçilince boş saatler burada görünür.");
        ozetiGuncelle();
    }

    function saatleriYukle() {
        var hizmet = $hizmetId.val(), hayvan = $hayvan.val(), tarih = $tarih.val();
        if (!hizmet || !hayvan || !tarih) {
            if (!ilkYukleme) { saatleriTemizle(); }
            return;
        }

        mesaj($saatAlani, "Boş saatler aranıyor...");
        $.getJSON(apiSaatler.replace("__id__", hizmet), { tarih: tarih, evcilHayvanId: hayvan })
            .done(function (sonuc) {
                $saatAlani.empty();
                if (!sonuc.hekimler.length) {
                    mesaj($saatAlani, sonuc.mesaj || "Bu tarihte uygun hekim yok.", "text-secondary");
                    return;
                }

                $.each(sonuc.hekimler, function (_, hekim) {
                    var adi = (hekim.unvan ? hekim.unvan + " " : "") + hekim.adSoyad;
                    var $kart = $("<div class='border rounded-3 p-3 mb-3'>")
                        .append($("<div class='fw-semibold'>").text(adi))
                        .append($("<div class='vk-helper-text mb-2'>").text(hekim.uzmanliklar.join(", ") || "Genel hekim"));
                    var $saatler = $("<div class='d-flex flex-wrap gap-2'>");
                    $.each(hekim.saatler, function (_, saat) {
                        $("<button type='button' class='vk-slot-pill'>").text(saat)
                            .attr({ "data-vet": hekim.veterinerId, "data-saat": saat, "data-ad": adi })
                            .appendTo($saatler);
                    });
                    $saatAlani.append($kart.append($saatler));
                });

                // Daha önce seçilmiş saat hâlâ listedeyse yeniden işaretle.
                var seciliVet = ilkYukleme ? ilkVet : $vetId.val();
                var seciliSaat = ilkYukleme ? ilkSaat : $saat.val();
                var $eski = $saatAlani.find(".vk-slot-pill").filter(function () {
                    return String($(this).data("vet")) === String(seciliVet) && String($(this).data("saat")) === String(seciliSaat);
                });
                if ($eski.length) {
                    $eski.addClass("selected");
                    ozetiGuncelle($eski.data("ad"));
                } else if (!ilkYukleme) {
                    $vetId.val("");
                    $saat.val("");
                    ozetiGuncelle();
                }
                ilkYukleme = false;
            })
            .fail(function (xhr) { mesaj($saatAlani, hataMetni(xhr), "text-danger small"); });
    }

    $hizmetListesi.on("click", ".vk-select-card", function () {
        hizmetSec($(this).data("id"));
        saatleriYukle();
    });

    $saatAlani.on("click", ".vk-slot-pill", function () {
        $saatAlani.find(".vk-slot-pill").removeClass("selected");
        $(this).addClass("selected");
        $vetId.val($(this).data("vet"));
        $saat.val($(this).data("saat"));
        yenidenDogrula($vetId);
        ozetiGuncelle($(this).data("ad"));
    });

    $klinik.on("change", function () { ilkYukleme = false; hizmetleriYukle(); saatleriTemizle(); });
    $hayvan.add($tarih).on("change", function () { ilkYukleme = false; saatleriYukle(); });

    if ($klinik.val()) {
        hizmetleriYukle();
    }
})(window.jQuery);
