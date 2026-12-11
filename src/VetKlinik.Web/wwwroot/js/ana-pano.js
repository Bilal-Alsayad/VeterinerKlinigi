// Ana sayfadaki boş saat panosu: saate dokununca seçilir, alttaki "Randevu al" düğmesi o saate gider.
// JavaScript yoksa saat bağlantıları doğrudan randevu formuna gider.
(function () {
    var pano = document.querySelector("[data-pano]");
    if (!pano) {
        return;
    }

    var ozet = pano.querySelector("[data-pano-ozet]");
    var cta = pano.querySelector("[data-pano-cta]");

    pano.addEventListener("click", function (e) {
        var cip = e.target.closest("[data-pano-saat]");
        if (!cip || e.metaKey || e.ctrlKey || e.shiftKey) {
            return;
        }

        // Seçili saate ikinci kez dokunmak doğrudan forma götürür.
        if (cip.getAttribute("aria-pressed") === "true") {
            return;
        }

        e.preventDefault();
        pano.querySelectorAll("[data-pano-saat][aria-pressed='true']").forEach(function (c) {
            c.setAttribute("aria-pressed", "false");
        });
        cip.setAttribute("aria-pressed", "true");

        if (ozet) {
            ozet.textContent = "Seçilen: " + cip.dataset.ad + " · " + cip.dataset.saat;
            ozet.classList.add("text-body", "fw-semibold");
        }
        if (cta) {
            cta.href = cip.href;
            cta.firstChild.textContent = cip.dataset.saat + " için randevu al ";
        }
    });
})();
