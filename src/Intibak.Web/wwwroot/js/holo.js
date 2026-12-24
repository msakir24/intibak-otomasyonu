// Tam ekran holografik geçiş: kaydırmaya bağlı ilerleme.
//   --p:  yaklaşma (bölümün üst kenarı ekranın altından üstüne gelirken 0→1)
//   --t:  devralma (sahne yapıştıktan sonraki ~0,55 ekranlık kaydırmada 0→1)
//   --te: --t'nin yumuşatılmış hâli (smoothstep); sahnenin büyümesi için
//   --filigran (kökte): ana sayfa filigranının görünürlüğü. Bölümün üst kenarı ekranın altından girip ekranın
//         %30'una çıkarken 1→0'a yumuşakça iner (smoothstep); yukarı kaydırınca aynı yoldan geri gelir.
//   --filigran-kayma (kökte): filigranın yavaş süzülmesi (paralaks). Sayfa kaydırıldıkça filigran sayfada
//         kaydırmanın KAYMA katı kadar aşağı ilerler; ekranda içerikten daha yavaş yukarı kayar (her genişlikte).
// Bölüm sayfanın son bölümüdür (CSS'te 170lvh): devralmadan sonra ~0,1–0,15 ekranlık kaydırmayla sayfa tam ekran sahnede biter.
// Değerler kaydırma başına en fazla bir kez (requestAnimationFrame) ve yalnızca değiştiklerinde yazılır; filigran
// süzüldüğü için dinleyici sayfa boyunca açıktır; bölüm uzaktayken bölümün kendi değerleri (--p, --t, --te) 0'da
// sabit kaldığından yeniden yazılmaz. Kaydırma engellenmez (pasif dinleyici). Sürekli hareketler (.oynat) yalnızca sahne büyük
// ölçüde açıkken çalışır.
(function () {
    "use strict";

    var DEVRALMA = 0.55; // ekran yüksekliği cinsinden devralma mesafesi
    var FILIGRAN_BAS = 1; // filigran, bölümün üst kenarı ekranın bu oranına gelince sönmeye başlar (1: ekranın altı)
    var FILIGRAN_SON = 0.3; // ve bu orana gelince tamamen söner
    var KAYMA = 0.6; // filigranın sayfadaki ilerlemesi / kaydırma

    var bolum = document.querySelector("[data-holo]");
    if (!bolum) return;

    if (window.matchMedia("(prefers-reduced-motion: reduce)").matches || !("IntersectionObserver" in window)) {
        return; // CSS'teki --p, --t, --te: 1 son hâli gösterir
    }

    var kok = document.documentElement;
    var bekliyor = false;
    var gorunur = false;
    var sonFiligran = "";
    var sonKayma = "";
    var sonBolum = "";

    // Filigranın kaydırmaya bağlı hâli (süzülme, sönme) yalnızca bu betik çalışırken; aksi hâlde CSS durağan hâli gösterir.
    kok.classList.add("filigran-canli");

    function sinirla(x) { return Math.max(0, Math.min(1, x)); }

    function hesapla() {
        bekliyor = false;
        var k = bolum.getBoundingClientRect();
        var h = window.innerHeight;
        var p = sinirla((h - k.top) / h);
        // Devralma mesafesi, bölümde kalan kaydırma payını aşmaz: telefonda adres çubuğu gizlenip ekran uzasa da sahne,
        // sayfa bitmeden tam ekrana ulaşır (son ~0,1 ekran tam ekran sahnede geçer). Masaüstünde değer değişmez.
        var mesafe = Math.max(h * 0.2, Math.min(h * DEVRALMA, k.height - h * 1.1));
        var t = sinirla(-k.top / mesafe);
        var te = t * t * (3 - 2 * t);
        var degerler = p.toFixed(3) + " " + t.toFixed(3);
        if (degerler !== sonBolum) {
            sonBolum = degerler;
            bolum.style.setProperty("--p", p.toFixed(3));
            bolum.style.setProperty("--t", t.toFixed(3));
            bolum.style.setProperty("--te", te.toFixed(3));
        }
        var f = sinirla((k.top - h * FILIGRAN_SON) / (h * (FILIGRAN_BAS - FILIGRAN_SON)));
        f = (f * f * (3 - 2 * f)).toFixed(3);
        if (f !== sonFiligran) {
            sonFiligran = f;
            kok.style.setProperty("--filigran", f);
        }
        var kayma = Math.round(window.scrollY * KAYMA) + "px";
        if (kayma !== sonKayma) {
            sonKayma = kayma;
            kok.style.setProperty("--filigran-kayma", kayma);
        }
        bolum.classList.toggle("oynat", gorunur && t > 0.6);
        // Bölümün sonu ekrana girdiyse sahne artık yapışık değil, normal akışla yukarı kayıyor:
        // headbar diğer içeriklerde olduğu gibi yeniden üstte görünür.
        bolum.classList.toggle("akista", k.bottom < h - 1);
    }

    function istek() {
        if (!bekliyor) {
            bekliyor = true;
            window.requestAnimationFrame(hesapla);
        }
    }

    hesapla();

    window.addEventListener("scroll", istek, { passive: true });
    window.addEventListener("resize", istek, { passive: true });

    // Görünürlük yalnızca bölümün kendi değerleri ve sürekli hareketleri (.oynat) içindir.
    new IntersectionObserver(function (kayitlar) {
        gorunur = kayitlar[0].isIntersecting;
        hesapla();
    }, { rootMargin: "120px 0px 20% 0px" }).observe(bolum);
})();
