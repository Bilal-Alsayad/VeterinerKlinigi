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
    // Bağlantıda veya hatalı gönderimden sonra gelen hekim+saat, hayvan seçilip saatler ilk kez yüklenene kadar bekletilir.
    var ilkVetAd = String($form.data("sec-vet-ad") || "");
    var bekleyenSecim = ilkVet && ilkSaat ? { vet: ilkVet, saat: ilkSaat, ad: ilkVetAd } : null;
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

    function bekleyenSecimMetni() {
        return bekleyenSecim.ad ? bekleyenSecim.ad + " · " + bekleyenSecim.saat : bekleyenSecim.saat;
    }

    function ozetiGuncelle(vetAd) {
        var h = hizmetler[$hizmetId.val()];
        $("#ozet-hizmet").text(h ? h.ad + " (" + h.sureDakika + " dk)" : "-");
        $("#ozet-ucret").text(h ? para(h.ucret) : "-");
        var $ozetSaat = $("#ozet-saat");
        if (vetAd && $saat.val()) {
            $ozetSaat.text(vetAd + " · " + $saat.val());
        } else if (bekleyenSecim) {
            $ozetSaat.empty()
                .append(document.createTextNode(bekleyenSecimMetni()))
                .append($("<span class='d-block small fw-normal text-secondary'>").text("hayvan seçilince onaylanır"));
        } else {
            $ozetSaat.text("-");
        }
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
            if (bekleyenSecim) {
                mesaj($saatAlani, "Seçtiğiniz " + bekleyenSecimMetni() + " saati, evcil hayvanınızı seçince burada işaretlenecek.", "vk-pending-hint");
            } else if (!ilkYukleme) {
                saatleriTemizle();
            }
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

                if (sonuc.mesaj) {
                    mesaj($saatAlani, sonuc.mesaj, "text-secondary small mb-2");
                }

                $.each(sonuc.hekimler, function (_, hekim) {
                    var adi = (hekim.unvan ? hekim.unvan + " " : "") + hekim.adSoyad;
                    var $kart = $("<div class='border rounded-3 p-3 mb-3'>")
                        .append($("<div class='fw-semibold'>").text(adi))
                        .append($("<div class='vk-helper-text mb-2'>").text(hekim.uzmanliklar.join(", ") || "Genel hekim"));
                    var $saatler = $("<div class='d-flex flex-wrap gap-2'>");

                    // Boş ve dolu saatler tek listede, saat sırasıyla. Dolu saat kırmızı ve seçilemez.
                    var hepsi = $.map(hekim.saatler, function (s) { return { saat: s, dolu: false }; })
                        .concat($.map(hekim.doluSaatler || [], function (s) { return { saat: s, dolu: true }; }))
                        .sort(function (a, b) { return a.saat < b.saat ? -1 : a.saat > b.saat ? 1 : 0; });
                    $.each(hepsi, function (_, s) {
                        var $cip = $("<button type='button' class='vk-slot-pill'>").text(s.saat);
                        if (s.dolu) {
                            $cip.addClass("is-dolu").prop("disabled", true)
                                .attr({ title: "Bu saat dolu", "aria-label": s.saat + ", dolu" });
                        } else {
                            $cip.attr({ "data-vet": hekim.veterinerId, "data-saat": s.saat, "data-ad": adi });
                        }
                        $cip.appendTo($saatler);
                    });
                    $saatAlani.append($kart.append($saatler));
                });

                // Daha önce seçilmiş saat hâlâ boşsa yeniden işaretle.
                var seciliVet = bekleyenSecim ? bekleyenSecim.vet : $vetId.val();
                var seciliSaat = bekleyenSecim ? bekleyenSecim.saat : $saat.val();
                var $eski = $saatAlani.find(".vk-slot-pill:not(:disabled)").filter(function () {
                    return String($(this).data("vet")) === String(seciliVet) && String($(this).data("saat")) === String(seciliSaat);
                });
                if ($eski.length) {
                    $eski.addClass("selected");
                    $vetId.val($eski.data("vet"));
                    $saat.val($eski.data("saat"));
                    ozetiGuncelle($eski.data("ad"));
                } else if (!ilkYukleme || bekleyenSecim) {
                    var kayipSaat = bekleyenSecim ? bekleyenSecimMetni() : null;
                    bekleyenSecim = null;
                    $vetId.val("");
                    $saat.val("");
                    ozetiGuncelle();
                    if (kayipSaat) {
                        $saatAlani.prepend($("<p class='vk-pending-hint'>").text("Seçtiğiniz " + kayipSaat + " saati artık dolu; lütfen listeden başka bir saat seçin."));
                    }
                }
                ilkYukleme = false;
                bekleyenSecim = null;
            })
            .fail(function (xhr) { mesaj($saatAlani, hataMetni(xhr), "text-danger small"); });
    }

    $hizmetListesi.on("click", ".vk-select-card", function () {
        hizmetSec($(this).data("id"));
        saatleriYukle();
    });

    $saatAlani.on("click", ".vk-slot-pill:not(:disabled)", function () {
        $saatAlani.find(".vk-slot-pill").removeClass("selected");
        $(this).addClass("selected");
        $vetId.val($(this).data("vet"));
        $saat.val($(this).data("saat"));
        yenidenDogrula($vetId);
        ozetiGuncelle($(this).data("ad"));
    });

    $klinik.on("change", function () { ilkYukleme = false; bekleyenSecim = null; hizmetleriYukle(); saatleriTemizle(); });
    $hayvan.add($tarih).on("change", function () { ilkYukleme = false; saatleriYukle(); });

    if ($klinik.val()) {
        hizmetleriYukle();
    }
})(window.jQuery);
