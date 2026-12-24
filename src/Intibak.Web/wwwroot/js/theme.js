// Tema değiştirme. İlk tema <head> içindeki satır içi betikle, sayfa çizilmeden önce uygulanır;
// bu dosya yalnızca [data-tema-degistir] düğmelerini bağlar.
(function () {
    "use strict";

    var ANAHTAR = "intibak-tema";
    var kok = document.documentElement;

    function kaydet(tema) {
        try { localStorage.setItem(ANAHTAR, tema); } catch (e) { /* gizli sekme vb. */ }
    }

    function uygula(tema) {
        kok.setAttribute("data-theme", tema);
        var etiket = tema === "dark" ? "Açık temaya geç" : "Koyu temaya geç";
        document.querySelectorAll("[data-tema-degistir]").forEach(function (dugme) {
            dugme.setAttribute("aria-label", etiket);
            dugme.setAttribute("data-ipucu", etiket);
        });
    }

    document.addEventListener("click", function (olay) {
        var dugme = olay.target.closest("[data-tema-degistir]");
        if (!dugme) return;
        var yeni = kok.getAttribute("data-theme") === "dark" ? "light" : "dark";
        uygula(yeni);
        kaydet(yeni);
    });

    uygula(kok.getAttribute("data-theme") || "light");
})();
