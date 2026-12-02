// Fotoğraf seçilince tarayıcıda hızlı kontrol (2 MB ve uzantı). Asıl kontrol sunucuda IFotografService içinde yapılır.
(function () {
    var girdi = document.getElementById("Foto");
    if (!girdi) {
        return;
    }

    var uyari = document.getElementById("foto-uyari");
    var izinli = [".jpg", ".jpeg", ".png", ".webp"];
    var enBuyuk = 2 * 1024 * 1024;

    girdi.addEventListener("change", function () {
        var dosya = girdi.files[0];
        uyari.textContent = "";
        if (!dosya) {
            return;
        }

        var uzanti = dosya.name.substring(dosya.name.lastIndexOf(".")).toLowerCase();
        if (izinli.indexOf(uzanti) === -1 || dosya.size > enBuyuk) {
            uyari.textContent = "Yalnızca JPG, PNG veya WEBP, en fazla 2 MB.";
            girdi.value = "";
        }
    });
})();
