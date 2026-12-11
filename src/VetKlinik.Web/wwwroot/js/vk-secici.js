// Tarih, saat ve açılır liste için sitenin kendi seçicileri.
// Tarayıcının kendi pencereleri dil ve renk açısından özelleştirilemediği için, asıl <input>/<select>
// görünmez hâlde formda kalır (model bağlama ve doğrulama ona bakar) ve üstüne bu bileşen çizilir.
// Odak her zaman görünen alanda kalır; liste ve takvim aria-activedescendant ile klavyeden yönetilir.
(function () {
    "use strict";

    var AYLAR = ["Ocak", "Şubat", "Mart", "Nisan", "Mayıs", "Haziran", "Temmuz", "Ağustos", "Eylül", "Ekim", "Kasım", "Aralık"];
    var GUNLER = ["Pt", "Sa", "Ça", "Pe", "Cu", "Ct", "Pz"];
    var sayac = 0;
    var acikOlan = null;

    function yeniId(onek) { sayac += 1; return "vk-" + onek + "-" + sayac; }
    function iki(n) { return (n < 10 ? "0" : "") + n; }
    function el(etiket, sinif, metin) {
        var e = document.createElement(etiket);
        if (sinif) { e.className = sinif; }
        if (metin !== undefined) { e.textContent = metin; }
        return e;
    }

    // ---------- Ortak kabuk ----------

    function kabukKur(asil, gorunen, pencere) {
        var sarmal = el("div", "vk-picker");
        asil.parentNode.insertBefore(sarmal, asil);
        sarmal.appendChild(asil);
        sarmal.appendChild(gorunen);
        asil.classList.add("vk-picker-native");
        asil.setAttribute("tabindex", "-1");
        asil.setAttribute("aria-hidden", "true");

        var tur = gorunen.tagName === "BUTTON" ? "form-select" : "form-control";
        ["sm", "lg"].forEach(function (boy) {
            if (asil.classList.contains("form-control-" + boy) || asil.classList.contains("form-select-" + boy)) {
                gorunen.classList.add(tur + "-" + boy);
            }
        });

        pencere.id = yeniId("pop");
        pencere.className += " vk-pop";
        pencere.hidden = true;
        document.body.appendChild(pencere);
        gorunen.setAttribute("aria-controls", pencere.id);
        gorunen.setAttribute("aria-expanded", "false");

        // Etiket görünen alanı işaret etsin.
        if (asil.id) {
            var etiket = document.querySelector("label[for='" + asil.id + "']");
            if (etiket) {
                if (!etiket.id) { etiket.id = yeniId("lbl"); }
                gorunen.setAttribute("aria-labelledby", etiket.id);
                etiket.addEventListener("click", function (e) { e.preventDefault(); gorunen.focus(); });
            }
        }

        // Doğrulama asıl alana odaklanmak isterse görünene aktar.
        asil.addEventListener("focus", function () { gorunen.focus(); });

        // Hata ve devre dışı durumlarını yansıt.
        function durumuYansit() {
            gorunen.classList.toggle("input-validation-error", asil.classList.contains("input-validation-error"));
            gorunen.disabled = asil.disabled;
        }
        new MutationObserver(durumuYansit).observe(asil, { attributes: true, attributeFilter: ["class", "disabled"] });
        durumuYansit();

        // Pencere içine tıklanınca odak görünen alandan kaçmasın.
        pencere.addEventListener("mousedown", function (e) { e.preventDefault(); });

        var kontrol = {
            sarmal: sarmal,
            acikMi: function () { return !pencere.hidden; },
            ac: function () {
                if (gorunen.disabled || !pencere.hidden) { return; }
                if (acikOlan && acikOlan !== kontrol) { acikOlan.kapat(); }
                acikOlan = kontrol;
                pencere.hidden = false;
                gorunen.setAttribute("aria-expanded", "true");
                konumla();
            },
            kapat: function () {
                if (pencere.hidden) { return; }
                pencere.hidden = true;
                gorunen.setAttribute("aria-expanded", "false");
                gorunen.removeAttribute("aria-activedescendant");
                if (acikOlan === kontrol) { acikOlan = null; }
            },
            konumla: konumla,
            pencere: pencere,
            gorunen: gorunen
        };

        function konumla() {
            if (pencere.hidden) { return; }
            var r = gorunen.getBoundingClientRect();
            pencere.style.minWidth = r.width + "px";
            var y = pencere.offsetHeight;
            var altta = window.innerHeight - r.bottom;
            var ust = altta < y + 12 && r.top > altta ? r.top - y - 6 : r.bottom + 6;
            var sol = Math.min(r.left, window.innerWidth - pencere.offsetWidth - 8);
            pencere.style.top = Math.max(8, ust) + "px";
            pencere.style.left = Math.max(8, sol) + "px";
        }

        gorunen.addEventListener("blur", function () { kontrol.kapat(); });
        return kontrol;
    }

    document.addEventListener("mousedown", function (e) {
        if (acikOlan && !acikOlan.sarmal.contains(e.target) && !acikOlan.pencere.contains(e.target)) { acikOlan.kapat(); }
    });
    window.addEventListener("resize", function () { if (acikOlan) { acikOlan.konumla(); } });
    window.addEventListener("scroll", function () { if (acikOlan) { acikOlan.konumla(); } }, true);

    // Değeri asıl alana yaz ve sayfadaki dinleyicilere haber ver.
    function asilaYaz(asil, deger) {
        if (asil.value === deger) { return; }
        asil.value = deger;
        asil.dispatchEvent(new Event("input", { bubbles: true }));
        asil.dispatchEvent(new Event("change", { bubbles: true }));
        var $ = window.jQuery;
        if ($ && asil.form && $(asil.form).data("validator") && asil.classList.contains("input-validation-error")) {
            $(asil).valid();
        }
    }

    // ---------- Açılır liste ----------

    function listeKur(asil) {
        var dugme = el("button", "form-select vk-picker-select");
        dugme.type = "button";
        dugme.setAttribute("aria-haspopup", "listbox");
        var yazi = el("span", "vk-picker-text");
        dugme.appendChild(yazi);
        var liste = el("div", "vk-pop-list");
        liste.setAttribute("role", "listbox");
        var k = kabukKur(asil, dugme, liste);
        var etkin = -1;
        var aranan = "", aramaZamani = 0;

        function secenekler() { return Array.prototype.filter.call(asil.options, function (o) { return !o.hidden; }); }

        function yaziyiGuncelle() {
            var o = asil.options[asil.selectedIndex];
            yazi.textContent = o ? o.text : "";
            yazi.classList.toggle("is-placeholder", !o || o.value === "");
        }

        function ciz() {
            liste.innerHTML = "";
            secenekler().forEach(function (o, i) {
                var s = el("div", "vk-pop-option", o.text);
                s.id = liste.id + "-" + i;
                s.setAttribute("role", "option");
                s.setAttribute("aria-selected", o.selected ? "true" : "false");
                if (o.disabled) { s.setAttribute("aria-disabled", "true"); }
                s.addEventListener("click", function () { if (!o.disabled) { sec(i); } });
                s.addEventListener("mousemove", function () { etkinYap(i, false); });
                liste.appendChild(s);
            });
        }

        function etkinYap(i, kaydir) {
            var ogeler = liste.children;
            if (!ogeler.length) { return; }
            etkin = Math.max(0, Math.min(ogeler.length - 1, i));
            Array.prototype.forEach.call(ogeler, function (o, j) { o.classList.toggle("is-active", j === etkin); });
            dugme.setAttribute("aria-activedescendant", ogeler[etkin].id);
            if (kaydir) { ogeler[etkin].scrollIntoView({ block: "nearest" }); }
        }

        function sec(i) {
            var o = secenekler()[i];
            if (!o) { return; }
            k.kapat();
            asilaYaz(asil, o.value);
            yaziyiGuncelle();
        }

        function ac() {
            ciz();
            k.ac();
            var secili = secenekler().indexOf(asil.options[asil.selectedIndex]);
            etkinYap(secili < 0 ? 0 : secili, true);
        }

        dugme.addEventListener("click", function () { if (k.acikMi()) { k.kapat(); } else { ac(); } });
        dugme.addEventListener("keydown", function (e) {
            var acik = k.acikMi();
            switch (e.key) {
                case "ArrowDown": e.preventDefault(); if (!acik) { ac(); } else { etkinYap(etkin + 1, true); } return;
                case "ArrowUp": e.preventDefault(); if (!acik) { ac(); } else { etkinYap(etkin - 1, true); } return;
                case "Home": if (acik) { e.preventDefault(); etkinYap(0, true); } return;
                case "End": if (acik) { e.preventDefault(); etkinYap(liste.children.length - 1, true); } return;
                case "Enter": case " ":
                    e.preventDefault();
                    if (acik) { sec(etkin); } else { ac(); }
                    return;
                case "Escape": if (acik) { e.preventDefault(); k.kapat(); } return;
                case "Tab": if (acik) { k.kapat(); } return;
            }
            // Harfe basınca o harfle başlayan seçeneğe git.
            if (e.key.length === 1 && !e.ctrlKey && !e.metaKey && !e.altKey) {
                var simdi = Date.now();
                aranan = (simdi - aramaZamani > 700 ? "" : aranan) + e.key.toLocaleLowerCase("tr");
                aramaZamani = simdi;
                var liste2 = secenekler();
                for (var i = 0; i < liste2.length; i++) {
                    if (liste2[i].text.toLocaleLowerCase("tr").indexOf(aranan) === 0) {
                        if (acik) { etkinYap(i, true); } else { sec(i); }
                        break;
                    }
                }
            }
        });

        asil.addEventListener("change", yaziyiGuncelle);
        new MutationObserver(function () { yaziyiGuncelle(); if (k.acikMi()) { ciz(); } })
            .observe(asil, { childList: true, subtree: true });
        yaziyiGuncelle();
    }

    // ---------- Tarih ----------

    function isoTarih(s) {
        var m = /^(\d{4})-(\d{2})-(\d{2})$/.exec(s || "");
        if (!m) { return null; }
        var t = new Date(+m[1], +m[2] - 1, +m[3]);
        return t.getMonth() === +m[2] - 1 ? t : null;
    }
    function isoYaz(t) { return t.getFullYear() + "-" + iki(t.getMonth() + 1) + "-" + iki(t.getDate()); }
    function trYaz(t) { return iki(t.getDate()) + "." + iki(t.getMonth() + 1) + "." + t.getFullYear(); }
    function trOku(s) {
        var m = /^(\d{1,2})\.(\d{1,2})\.(\d{4})$/.exec(s || "");
        if (!m) { return null; }
        var t = new Date(+m[3], +m[2] - 1, +m[1]);
        return t.getMonth() === +m[2] - 1 && t.getDate() === +m[1] ? t : null;
    }
    function ayniGun(a, b) { return a && b && a.getFullYear() === b.getFullYear() && a.getMonth() === b.getMonth() && a.getDate() === b.getDate(); }

    function tarihKur(asil) {
        var giris = el("input", "form-control vk-picker-input");
        giris.type = "text";
        giris.inputMode = "numeric";
        giris.autocomplete = "off";
        giris.placeholder = "gg.aa.yyyy";
        giris.setAttribute("aria-haspopup", "dialog");
        var pencere = el("div", "vk-cal");
        pencere.setAttribute("role", "dialog");
        pencere.setAttribute("aria-label", "Tarih seçin");
        var k = kabukKur(asil, giris, pencere);
        k.sarmal.classList.add("has-icon");
        var ikon = el("i", "bi bi-calendar3 vk-picker-icon");
        ikon.setAttribute("aria-hidden", "true");
        k.sarmal.appendChild(ikon);

        var gorunum = "gun", gorulen = new Date(), etkin = null;
        var bugun = new Date(); bugun.setHours(0, 0, 0, 0);

        function sinirlar() { return { min: isoTarih(asil.min), max: isoTarih(asil.max) }; }
        function izinli(t) { var s = sinirlar(); return (!s.min || t >= s.min) && (!s.max || t <= s.max); }
        function secili() { return isoTarih(asil.value); }

        function yaziyiGuncelle() { var t = secili(); giris.value = t ? trYaz(t) : ""; }

        function sec(t) {
            if (!izinli(t)) { return; }
            asilaYaz(asil, isoYaz(t));
            yaziyiGuncelle();
            k.kapat();
        }

        function dugme(metin, sinif, etiket, is) {
            var b = el("button", sinif, metin);
            b.type = "button";
            b.tabIndex = -1;
            if (etiket) { b.setAttribute("aria-label", etiket); }
            b.addEventListener("click", is);
            return b;
        }

        function ciz() {
            pencere.innerHTML = "";
            var bas = el("div", "vk-cal-head");
            var baslik;
            if (gorunum === "gun") { baslik = AYLAR[gorulen.getMonth()] + " " + gorulen.getFullYear(); }
            else if (gorunum === "ay") { baslik = String(gorulen.getFullYear()); }
            else { var y0 = gorulen.getFullYear() - (gorulen.getFullYear() % 12); baslik = y0 + "–" + (y0 + 11); }

            bas.appendChild(dugme("", "vk-cal-nav", "Önceki", function () { kaydir(-1); }));
            bas.lastChild.innerHTML = "<i class='bi bi-chevron-left' aria-hidden='true'></i>";
            bas.appendChild(dugme(baslik, "vk-cal-title", "Görünümü değiştir", function () {
                gorunum = gorunum === "gun" ? "ay" : "yil"; ciz();
            }));
            bas.appendChild(dugme("", "vk-cal-nav", "Sonraki", function () { kaydir(1); }));
            bas.lastChild.innerHTML = "<i class='bi bi-chevron-right' aria-hidden='true'></i>";
            pencere.appendChild(bas);

            if (gorunum === "gun") { gunleriCiz(); }
            else if (gorunum === "ay") { izgaraCiz(12, function (i) { return AYLAR[i].slice(0, 3); }, function (i) {
                var t = secili();
                return t && t.getMonth() === i && t.getFullYear() === gorulen.getFullYear();
            }, function (i) { gorulen = new Date(gorulen.getFullYear(), i, 1); gorunum = "gun"; ciz(); }); }
            else {
                var y0b = gorulen.getFullYear() - (gorulen.getFullYear() % 12);
                izgaraCiz(12, function (i) { return String(y0b + i); }, function (i) {
                    return secili() && secili().getFullYear() === y0b + i;
                }, function (i) { gorulen = new Date(y0b + i, gorulen.getMonth(), 1); gorunum = "ay"; ciz(); });
            }

            var alt = el("div", "vk-cal-foot");
            alt.appendChild(dugme("Bugün", "vk-cal-link", null, function () { if (izinli(bugun)) { sec(new Date(bugun)); } else { gorulen = new Date(bugun); gorunum = "gun"; ciz(); } }));
            alt.appendChild(dugme("Temizle", "vk-cal-link is-muted", null, function () { asilaYaz(asil, ""); yaziyiGuncelle(); k.kapat(); }));
            pencere.appendChild(alt);
            k.konumla();
        }

        function izgaraCiz(adet, metin, seciliMi, tikla) {
            var izgara = el("div", "vk-cal-grid is-wide");
            for (var i = 0; i < adet; i++) {
                (function (i) {
                    var b = dugme(metin(i), "vk-cal-cell", null, function () { tikla(i); });
                    if (seciliMi(i)) { b.classList.add("is-selected"); }
                    izgara.appendChild(b);
                })(i);
            }
            pencere.appendChild(izgara);
        }

        function gunleriCiz() {
            var izgara = el("div", "vk-cal-grid");
            izgara.setAttribute("role", "grid");
            GUNLER.forEach(function (g) { var h = el("div", "vk-cal-dow", g); h.setAttribute("aria-hidden", "true"); izgara.appendChild(h); });
            var ilk = new Date(gorulen.getFullYear(), gorulen.getMonth(), 1);
            var bosluk = (ilk.getDay() + 6) % 7;
            var baslangic = new Date(ilk); baslangic.setDate(1 - bosluk);
            var sec0 = secili();
            for (var i = 0; i < 42; i++) {
                (function (t) {
                    var b = dugme(String(t.getDate()), "vk-cal-cell", t.getDate() + " " + AYLAR[t.getMonth()] + " " + t.getFullYear(), function () { sec(t); });
                    b.id = pencere.id + "-" + isoYaz(t);
                    if (t.getMonth() !== gorulen.getMonth()) { b.classList.add("is-outside"); }
                    if (ayniGun(t, bugun)) { b.classList.add("is-today"); }
                    if (ayniGun(t, sec0)) { b.classList.add("is-selected"); b.setAttribute("aria-current", "date"); }
                    if (ayniGun(t, etkin)) { b.classList.add("is-active"); }
                    if (!izinli(t)) { b.disabled = true; }
                    izgara.appendChild(b);
                })(new Date(baslangic.getFullYear(), baslangic.getMonth(), baslangic.getDate() + i));
            }
            pencere.appendChild(izgara);
            if (etkin) { giris.setAttribute("aria-activedescendant", pencere.id + "-" + isoYaz(etkin)); }
        }

        function kaydir(yon) {
            if (gorunum === "gun") { gorulen = new Date(gorulen.getFullYear(), gorulen.getMonth() + yon, 1); }
            else if (gorunum === "ay") { gorulen = new Date(gorulen.getFullYear() + yon, gorulen.getMonth(), 1); }
            else { gorulen = new Date(gorulen.getFullYear() + 12 * yon, gorulen.getMonth(), 1); }
            ciz();
        }

        function ac() {
            if (k.acikMi()) { return; }
            var t = secili() || trOku(giris.value);
            var s = sinirlar();
            etkin = t || (s.min && bugun < s.min ? new Date(s.min) : new Date(bugun));
            gorulen = new Date(etkin.getFullYear(), etkin.getMonth(), 1);
            gorunum = "gun";
            k.ac();
            ciz();
        }

        function etkinTasi(gun) {
            etkin = new Date(etkin.getFullYear(), etkin.getMonth(), etkin.getDate() + gun);
            gorulen = new Date(etkin.getFullYear(), etkin.getMonth(), 1);
            gorunum = "gun";
            ciz();
        }

        giris.addEventListener("click", ac);
        giris.addEventListener("keydown", function (e) {
            var acik = k.acikMi();
            if (e.key === "Escape" && acik) { e.preventDefault(); k.kapat(); return; }
            if (!acik) {
                if (e.key === "ArrowDown" || (e.key === "Enter" && !giris.value)) { e.preventDefault(); ac(); }
                return;
            }
            if (gorunum !== "gun") { return; }
            var adim = { ArrowLeft: -1, ArrowRight: 1, ArrowUp: -7, ArrowDown: 7 }[e.key];
            if (adim) { e.preventDefault(); etkinTasi(adim); return; }
            if (e.key === "PageUp" || e.key === "PageDown") {
                e.preventDefault();
                etkin = new Date(etkin.getFullYear(), etkin.getMonth() + (e.key === "PageUp" ? -1 : 1), Math.min(etkin.getDate(), 28));
                etkinTasi(0);
                return;
            }
            if (e.key === "Enter") {
                e.preventDefault();
                var yazilan = trOku(giris.value);
                if (yazilan && !ayniGun(yazilan, secili())) { sec(yazilan); } else { sec(etkin); }
            }
        });

        // Yazarken noktaları kendisi koyar: 11122026 -> 11.12.2026
        giris.addEventListener("input", function () {
            var r = giris.value.replace(/\D/g, "").slice(0, 8);
            var y = r.slice(0, 2);
            if (r.length > 2) { y += "." + r.slice(2, 4); }
            if (r.length > 4) { y += "." + r.slice(4); }
            giris.value = y;
            var t = trOku(y);
            if (t) {
                etkin = t;
                if (k.acikMi()) { gorulen = new Date(t.getFullYear(), t.getMonth(), 1); gorunum = "gun"; ciz(); }
            }
        });

        giris.addEventListener("blur", function () {
            if (giris.value === "") { asilaYaz(asil, ""); return; }
            var t = trOku(giris.value);
            if (t && izinli(t)) { asilaYaz(asil, isoYaz(t)); }
            yaziyiGuncelle();
        });

        asil.addEventListener("change", yaziyiGuncelle);
        yaziyiGuncelle();
    }

    // ---------- Saat ----------

    function saatOku(s) {
        var m = /^(\d{1,2}):(\d{2})(?::\d{2}(?:\.\d+)?)?$/.exec((s || "").trim());
        if (!m || +m[1] > 23 || +m[2] > 59) { return null; }
        return { s: +m[1], d: +m[2] };
    }
    function saatYaz(z) { return iki(z.s) + ":" + iki(z.d); }

    function saatKur(asil) {
        var giris = el("input", "form-control vk-picker-input");
        giris.type = "text";
        giris.inputMode = "numeric";
        giris.autocomplete = "off";
        giris.placeholder = "ss:dd";
        giris.setAttribute("aria-haspopup", "dialog");
        var pencere = el("div", "vk-time-pop");
        pencere.setAttribute("role", "dialog");
        pencere.setAttribute("aria-label", "Saat seçin");
        var k = kabukKur(asil, giris, pencere);
        k.sarmal.classList.add("has-icon");
        var ikon = el("i", "bi bi-clock vk-picker-icon");
        ikon.setAttribute("aria-hidden", "true");
        k.sarmal.appendChild(ikon);

        var adimSn = parseInt(asil.getAttribute("step"), 10);
        var dakikaAdimi = adimSn >= 60 && 60 % (adimSn / 60) === 0 ? adimSn / 60 : 5;

        function secili() { return saatOku(asil.value); }
        function yaziyiGuncelle() { var z = secili(); giris.value = z ? saatYaz(z) : ""; }

        function yaz(z, kapat) {
            asilaYaz(asil, saatYaz(z));
            yaziyiGuncelle();
            if (kapat) { k.kapat(); } else { ciz(); }
        }

        function sutun(baslik, adet, adim, deger, tikla) {
            var s = el("div", "vk-time-col");
            s.appendChild(el("div", "vk-time-head", baslik));
            var liste = el("div", "vk-time-list");
            for (var v = 0; v < adet; v += adim) {
                (function (v) {
                    var b = el("button", "vk-time-cell" + (v === deger ? " is-selected" : ""), iki(v));
                    b.type = "button";
                    b.tabIndex = -1;
                    b.addEventListener("click", function () { tikla(v); });
                    liste.appendChild(b);
                })(v);
            }
            s.appendChild(liste);
            return s;
        }

        function ciz() {
            var z = secili();
            pencere.innerHTML = "";
            var govde = el("div", "vk-time-body");
            govde.appendChild(sutun("Saat", 24, 1, z ? z.s : -1, function (v) { yaz({ s: v, d: z ? z.d : 0 }, false); }));
            govde.appendChild(sutun("Dakika", 60, dakikaAdimi, z ? z.d : -1, function (v) { yaz({ s: z ? z.s : 9, d: v }, true); }));
            pencere.appendChild(govde);
            k.konumla();
            pencere.querySelectorAll(".vk-time-cell.is-selected").forEach(function (b) {
                b.parentNode.scrollTop = b.offsetTop - b.parentNode.clientHeight / 2 + b.offsetHeight / 2;
            });
            if (!z) {
                var dokuz = pencere.querySelector(".vk-time-list");
                if (dokuz && dokuz.children[9]) { dokuz.scrollTop = dokuz.children[9].offsetTop - 8; }
            }
        }

        function ac() { if (!k.acikMi()) { k.ac(); ciz(); } }

        function dakikaKaydir(yon) {
            var z = secili() || { s: 9, d: 0 };
            var top = (z.s * 60 + z.d + yon * dakikaAdimi + 1440) % 1440;
            yaz({ s: Math.floor(top / 60), d: top % 60 }, false);
        }

        giris.addEventListener("click", ac);
        giris.addEventListener("keydown", function (e) {
            var acik = k.acikMi();
            if (e.key === "Escape" && acik) { e.preventDefault(); k.kapat(); return; }
            if (e.key === "ArrowDown" || e.key === "ArrowUp") {
                e.preventDefault();
                if (!acik) { ac(); return; }
                dakikaKaydir(e.key === "ArrowUp" ? 1 : -1);
                return;
            }
            if (e.key === "Enter" && acik) { e.preventDefault(); k.kapat(); }
        });

        // Yazarken iki noktayı kendisi koyar: 0930 -> 09:30
        giris.addEventListener("input", function () {
            var r = giris.value.replace(/\D/g, "").slice(0, 4);
            giris.value = r.length > 2 ? r.slice(0, 2) + ":" + r.slice(2) : r;
        });

        giris.addEventListener("blur", function () {
            if (giris.value === "") { asilaYaz(asil, ""); return; }
            var z = saatOku(giris.value);
            if (z) { asilaYaz(asil, saatYaz(z)); }
            yaziyiGuncelle();
        });

        asil.addEventListener("change", yaziyiGuncelle);
        yaziyiGuncelle();
    }

    // ---------- Başlat ----------

    function baslat(kok) {
        (kok || document).querySelectorAll("select.form-select:not([multiple]):not([data-vk-yerel])").forEach(function (s) {
            if (!s.closest(".vk-picker")) { listeKur(s); }
        });
        (kok || document).querySelectorAll("input[type='date']:not([data-vk-yerel])").forEach(function (i) {
            if (!i.closest(".vk-picker")) { tarihKur(i); }
        });
        (kok || document).querySelectorAll("input[type='time']:not([data-vk-yerel])").forEach(function (i) {
            if (!i.closest(".vk-picker")) { saatKur(i); }
        });
    }

    window.vkSecici = { baslat: baslat };
    if (document.readyState === "loading") {
        document.addEventListener("DOMContentLoaded", function () { baslat(); });
    } else {
        baslat();
    }
})();
