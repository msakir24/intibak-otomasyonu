// Ana sayfa dışındaki öğrenci sayfalarında filigranın yavaş süzülmesi (css/filigran.css). Ana sayfadakiyle aynı hareket:
//   --filigran-kayma (kökte): sayfa kaydırıldıkça filigran sayfada kaydırmanın KAYMA katı kadar aşağı ilerler.
// Ana sayfada holo.js aynı değeri (hologram sönmesiyle birlikte) yazar; orada bu betik çalışmaz.
// Değer kaydırma başına en fazla bir kez (requestAnimationFrame) ve yalnızca değiştiğinde yazılır; dinleyici pasiftir.
// Azaltılmış harekette çalışmaz: filigran durağan kalır.
(function () {
    "use strict";

    var KAYMA = 0.6; // holo.js ile aynı

    if (document.querySelector("[data-holo]") || document.querySelector(".hazirlaniyor")) return;
    if (window.matchMedia("(prefers-reduced-motion: reduce)").matches) return;

    var kok = document.documentElement;
    var bekliyor = false;
    var sonKayma = "";

    kok.classList.add("filigran-canli");

    function hesapla() {
        bekliyor = false;
        var kayma = Math.round(window.scrollY * KAYMA) + "px";
        if (kayma !== sonKayma) {
            sonKayma = kayma;
            kok.style.setProperty("--filigran-kayma", kayma);
        }
    }

    hesapla();
    window.addEventListener("scroll", function () {
        if (!bekliyor) {
            bekliyor = true;
            window.requestAnimationFrame(hesapla);
        }
    }, { passive: true });
})();
