// Site geneli küçük davranışlar: tema düğmesi ve kaydırınca üst menü çizgisi.
(function () {
    var kok = document.documentElement;

    function temaEtiketleri() {
        var koyu = kok.getAttribute("data-bs-theme") === "dark";
        document.querySelectorAll("[data-tema-degistir]").forEach(function (d) {
            d.setAttribute("aria-label", koyu ? "Açık temaya geç" : "Koyu temaya geç");
            d.setAttribute("aria-pressed", koyu ? "true" : "false");
        });
    }

    document.addEventListener("click", function (e) {
        var dugme = e.target.closest("[data-tema-degistir]");
        if (!dugme) {
            return;
        }
        var yeni = kok.getAttribute("data-bs-theme") === "dark" ? "light" : "dark";
        kok.setAttribute("data-bs-theme", yeni);
        try { localStorage.setItem("vk-tema", yeni); } catch (err) { }
        temaEtiketleri();
    });

    temaEtiketleri();

    var ust = document.querySelector("[data-yapiskan-ust]");
    if (ust) {
        var guncelle = function () { ust.classList.toggle("is-scrolled", window.scrollY > 8); };
        window.addEventListener("scroll", guncelle, { passive: true });
        guncelle();
    }
})();
