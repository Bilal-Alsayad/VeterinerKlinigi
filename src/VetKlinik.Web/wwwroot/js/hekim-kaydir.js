// Ana sayfadaki hekim listesi tek satırdır; ok düğmeleri listeyi bir ekran sağa veya sola kaydırır.
// Telefonda parmakla da kayar (CSS scroll-snap). Bütün hekimler sığıyorsa düğmeler gizli kalır.
(function () {
    var liste = document.getElementById("hekim-listesi");
    var grup = document.querySelector("[data-hekim-dugmeler]");
    if (!liste || !grup) {
        return;
    }

    function dugmeleriGuncelle() {
        var sonKonum = liste.scrollWidth - liste.clientWidth;
        grup.classList.toggle("d-none", sonKonum <= 1);

        grup.querySelectorAll("[data-yon]").forEach(function (dugme) {
            var bitti = dugme.dataset.yon === "geri" ? liste.scrollLeft <= 1 : liste.scrollLeft >= sonKonum - 1;
            // "disabled" özelliği klavye odağını düşürür; bu yüzden sınıf ve aria-disabled kullanılır.
            dugme.classList.toggle("disabled", bitti);
            dugme.setAttribute("aria-disabled", bitti ? "true" : "false");
        });
    }

    grup.querySelectorAll("[data-yon]").forEach(function (dugme) {
        dugme.addEventListener("click", function () {
            liste.scrollBy({ left: dugme.dataset.yon === "geri" ? -liste.clientWidth : liste.clientWidth });
        });
    });

    liste.addEventListener("scroll", dugmeleriGuncelle, { passive: true });
    window.addEventListener("resize", dugmeleriGuncelle);
    dugmeleriGuncelle();
})();
