// Reddet / Tamamla / Not pencereleri: tıklanan butondaki randevu numarasını forma yazar.
(function () {
    document.querySelectorAll("#reddetModal, #tamamlaModal, #notModal").forEach(function (modal) {
        var form = modal.querySelector("form");
        var sablon = form.getAttribute("action"); // ".../Reddet/0"

        modal.addEventListener("show.bs.modal", function (olay) {
            var dugme = olay.relatedTarget;
            if (!dugme) {
                return;
            }

            form.setAttribute("action", sablon.replace(/\/0(\?.*)?$/, "/" + dugme.getAttribute("data-id")));
            modal.querySelector("[data-ozet]").textContent = dugme.getAttribute("data-ozet") || "";

            var alan = form.querySelector("textarea");
            alan.value = dugme.getAttribute("data-not") || "";
        });
    });
})();
