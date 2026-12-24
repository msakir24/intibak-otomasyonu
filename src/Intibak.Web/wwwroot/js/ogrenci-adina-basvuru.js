(() => {
    const form = document.querySelector("[data-adina]");
    if (!form) return;

    const ogrenciler = form.querySelector("[data-ogrenciler]");
    const ogrenciSablonu = document.querySelector("#adina-ogrenci-sablonu");
    const dersSablonu = document.querySelector("#adina-ders-sablonu");
    const ogrenciEkle = form.querySelector("[data-ogrenci-ekle]");

    function alanlariSirala() {
        const ogrenciSatirlari = [...ogrenciler.children];
        ogrenciEkle.disabled = ogrenciSatirlari.length >= Number(form.dataset.ogrenciSiniri);
        ogrenciSatirlari.forEach((ogrenci, i) => {
            ogrenci.querySelector("[data-ogrenci-baslik]").textContent = `Öğrenci ${i + 1}`;
            ogrenci.querySelector("[data-ogrenci-kaldir]").hidden = ogrenciSatirlari.length === 1;
            for (const alan of ogrenci.querySelectorAll("[name]")) {
                alan.name = alan.name.replace(/^Ogrenciler\[[^\]]+\]/, `Ogrenciler[${i}]`);
            }
            const dersler = [...ogrenci.querySelector("[data-dersler]").children];
            ogrenci.querySelector("[data-ders-ekle]").disabled = dersler.length >= Number(form.dataset.dersSiniri);
            dersler.forEach((ders, j) => {
                ders.querySelector("[data-ders-baslik]").textContent = `Ders ${j + 1}`;
                ders.querySelector("[data-ders-kaldir]").hidden = dersler.length === 1;
                for (const alan of ders.querySelectorAll("[name]")) {
                    alan.name = alan.name.replace(/\.Dersler\[[^\]]+\]/, `.Dersler[${j}]`);
                }
            });
        });
    }

    function talebiGoster(ogrenci) {
        const secilen = ogrenci.querySelector("[data-talep]").value === "2";
        const gerekce = ogrenci.querySelector("[data-gerekce]");
        gerekce.hidden = !secilen;
        gerekce.querySelector("textarea").required = secilen;
        for (const alan of ogrenci.querySelectorAll("[data-secilen]")) alan.hidden = !secilen;
    }

    function icerikleriListele(ogrenci, sifirla) {
        const icerikler = [...ogrenci.querySelector("[data-icerikler]").files];
        const onaylilar = [...ogrenci.querySelector("[data-onayli-icerikler]").files];
        for (const alan of ogrenci.querySelectorAll("[data-icerik-secimi]")) {
            const secim = sifirla ? "" : alan.value;
            alan.replaceChildren(new Option("Belge seçin", ""));
            icerikler.forEach((dosya, i) => alan.add(new Option(dosya.name, String(i + 1))));
            onaylilar.forEach((dosya, i) => alan.add(new Option(`Onaylı Türkçe · ${dosya.name}`, String(-i - 1))));
            alan.value = secim;
        }
    }

    function onayiSifirla(target) {
        const ogrenci = target.closest("[data-ogrenci]");
        if (ogrenci && !target.matches("[data-belge-onayi]")) {
            ogrenci.querySelector("[data-belge-onayi]").checked = false;
        }
    }

    form.addEventListener("input", ({ target }) => onayiSifirla(target));
    form.addEventListener("change", ({ target }) => {
        const ogrenci = target.closest("[data-ogrenci]");
        if (!ogrenci) return;
        if (target.matches("[data-talep]")) talebiGoster(ogrenci);
        if (target.matches("[data-icerikler], [data-onayli-icerikler]")) icerikleriListele(ogrenci, true);
        onayiSifirla(target);
    });

    form.addEventListener("click", ({ target }) => {
        const dugme = target.closest("button[data-ogrenci-ekle], button[data-ogrenci-kaldir], button[data-ders-ekle], button[data-ders-kaldir]");
        if (!dugme) return;

        const ogrenci = dugme.closest("[data-ogrenci]");
        const dersler = ogrenci?.querySelector("[data-dersler]");
        let odak;
        if (dugme.matches("[data-ogrenci-ekle]")) {
            ogrenciler.append(ogrenciSablonu.content.cloneNode(true));
            talebiGoster(ogrenciler.lastElementChild);
            odak = ogrenciler.lastElementChild.querySelector("[data-ogrenci-no]");
        } else if (dugme.matches("[data-ogrenci-kaldir]")) {
            ogrenci.remove();
            odak = ogrenciEkle;
        } else if (dugme.matches("[data-ders-ekle]")) {
            dersler.append(dersSablonu.content.cloneNode(true));
            icerikleriListele(ogrenci, false);
            talebiGoster(ogrenci);
            odak = dersler.lastElementChild.querySelector("input");
        } else {
            dugme.closest("[data-ders]").remove();
            odak = ogrenci.querySelector("[data-ders-ekle]");
        }
        if (ogrenci && dersler) ogrenci.querySelector("[data-belge-onayi]").checked = false;
        alanlariSirala();
        odak.focus();
    });

    alanlariSirala();
    for (const ogrenci of ogrenciler.children) talebiGoster(ogrenci);
    document.querySelector(".adina-hata")?.focus();
})();
