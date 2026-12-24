// İletiler paneli. Yerel <dialog> kullanılır: showModal() arka planı etkisizleştirir, odağı panelde tutar
// ve Escape ile kapanır. Bu dosya yalnızca açma/kapama ve dış tıklamayı bağlar.
(function () {
    "use strict";

    // Açan kontrol: kenardaki sekme; bazı sayfalarda içerikte ikinci bir düğme (ör. ana sayfadaki yeni ileti).
    var panel = document.getElementById("ileti-paneli");
    var acanlar = document.querySelectorAll("[data-ileti-ac]");
    if (!panel || acanlar.length === 0 || typeof panel.showModal !== "function") return;

    var sekme = acanlar[0];

    function ac(olay) {
        sekme = olay.currentTarget;
        panel.showModal();
        sekme.setAttribute("aria-expanded", "true");
    }

    function kapat() {
        panel.close();
    }

    acanlar.forEach(function (acan) {
        acan.addEventListener("click", ac);
    });

    panel.addEventListener("click", function (olay) {
        if (olay.target.closest("[data-ileti-kapat]")) {
            kapat();
            return;
        }
        // Panel içeriği .ileti-ic ile tamamen kaplı; dialog öğesinin kendisine gelen tıklama
        // yalnızca arka plandan (::backdrop) gelebilir. Konum ölçülmez, açılış geçişinden etkilenmez.
        if (olay.target === panel) {
            kapat();
        }
    });

    // Escape dahil her kapanışta odak açan kontrole döner.
    panel.addEventListener("close", function () {
        sekme.setAttribute("aria-expanded", "false");
        sekme.focus();
    });
})();
