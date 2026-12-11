// Ana sayfadaki "Tümü / Şu an açık" düğmeleri: kartlar tarayıcıda gizlenir/gösterilir.
(function ($) {
    $("[data-klinik-filtre]").on("click", function () {
        var sadeceAcik = $(this).data("klinik-filtre") === "acik";
        $("[data-klinik-filtre]").removeClass("btn-primary").addClass("btn-outline-secondary").attr("aria-pressed", "false");
        $(this).removeClass("btn-outline-secondary").addClass("btn-primary").attr("aria-pressed", "true");

        var $kartlar = $("[data-klinik]");
        $kartlar.removeClass("d-none");
        if (sadeceAcik) {
            $kartlar.filter("[data-acik='hayir']").addClass("d-none");
        }
        $("[data-klinik-bos]").toggleClass("d-none", !sadeceAcik || $kartlar.filter("[data-acik='evet']").length > 0);
    });
})(window.jQuery);
