// Müfredat: seçmeli yuva satırındaki bağlantı (#havuz-...) kapalı havuz bölümünü (<details>) açar.
// Betik çalışmazsa bölüm yine tıklanarak açılır; bu yalnızca kolaylıktır.
(function () {
    "use strict";

    function havuzuAc() {
        var hedef = location.hash ? document.getElementById(decodeURIComponent(location.hash.slice(1))) : null;
        if (hedef && hedef.tagName === "DETAILS") {
            hedef.open = true;
        }
    }

    window.addEventListener("hashchange", havuzuAc);
    havuzuAc();
})();
