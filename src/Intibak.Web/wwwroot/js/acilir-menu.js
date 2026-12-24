// Headbar açılır menüsü (açılma/kapanma düğmesi deseni). Tıklama, dokunma ve klavye her cihazda çalışır;
// fareyle üzerine gelince açılma yalnızca hassas işaretçili cihazlarda eklenir.
(function () {
    "use strict";

    var fareVar = window.matchMedia("(hover: hover) and (pointer: fine)");

    document.querySelectorAll("[data-acilir]").forEach(function (kap) {
        var dugme = kap.querySelector("[data-acilir-dugme]");
        var menu = document.getElementById(dugme.getAttribute("aria-controls"));
        var kapatZamanlayici = null;
        var uzerindeAcildi = false; // fareyle açılmışsa ilk tıklama menüyü kapatmasın

        function acik() { return dugme.getAttribute("aria-expanded") === "true"; }

        function ac() {
            clearTimeout(kapatZamanlayici);
            menu.hidden = false;
            dugme.setAttribute("aria-expanded", "true");
        }

        function kapat(odakDugmeye) {
            uzerindeAcildi = false;
            menu.hidden = true;
            dugme.setAttribute("aria-expanded", "false");
            if (odakDugmeye) dugme.focus();
        }

        function baglantilar() { return Array.prototype.slice.call(menu.querySelectorAll("a")); }

        dugme.addEventListener("click", function () {
            if (uzerindeAcildi) {
                uzerindeAcildi = false;
                return;
            }
            acik() ? kapat(false) : ac();
        });

        dugme.addEventListener("keydown", function (olay) {
            if (olay.key === "ArrowDown") {
                olay.preventDefault();
                ac();
                baglantilar()[0].focus();
            }
        });

        menu.addEventListener("keydown", function (olay) {
            var liste = baglantilar();
            var i = liste.indexOf(document.activeElement);
            if (olay.key === "ArrowDown") { olay.preventDefault(); liste[(i + 1) % liste.length].focus(); }
            if (olay.key === "ArrowUp") { olay.preventDefault(); liste[(i - 1 + liste.length) % liste.length].focus(); }
        });

        kap.addEventListener("keydown", function (olay) {
            if (olay.key === "Escape" && acik()) {
                olay.stopPropagation();
                kapat(true);
            }
        });

        // Odak menünün dışına çıkınca (Tab ile) kapanır.
        kap.addEventListener("focusout", function (olay) {
            if (acik() && !kap.contains(olay.relatedTarget)) kapat(false);
        });

        document.addEventListener("click", function (olay) {
            if (acik() && !kap.contains(olay.target)) kapat(false);
        });

        // Fareyle üzerine gelince açılan menü, odak dışarıdayken de Escape ile kapanır (WCAG 1.4.13).
        document.addEventListener("keydown", function (olay) {
            if (olay.key === "Escape" && acik()) kapat(false);
        });

        kap.addEventListener("mouseenter", function () {
            if (!fareVar.matches) return;
            if (!acik()) uzerindeAcildi = true;
            ac();
        });

        kap.addEventListener("mouseleave", function () {
            if (!fareVar.matches) return;
            kapatZamanlayici = setTimeout(function () { kapat(false); }, 180);
        });
    });
})();
