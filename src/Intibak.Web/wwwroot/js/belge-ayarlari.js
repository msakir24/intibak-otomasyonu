(() => {
    const form = document.querySelector('[data-belge-ayarlari]');
    if (!form) return;

    const uyeler = form.querySelector('[data-uyeler]');
    const taslak = form.querySelector('[data-yeni-uye]');
    const ekle = form.querySelector('[data-uye-ekle]');
    const sinir = Number(form.dataset.ustSinir);
    const alanlar = document.querySelectorAll('[data-onizleme]');
    const durum = document.querySelector('[data-onizleme-durum]');
    let zamanlayici;
    let istek;

    function uyeleriNumarala() {
        const satirlar = Array.from(uyeler.children);
        satirlar.forEach((uye, sira) => {
            uye.querySelector('[data-uye-baslik]').textContent = `Üye ${sira + 1}`;
            uye.querySelectorAll('[data-alan]').forEach(alan => {
                alan.name = `Uyeler[${sira}].${alan.dataset.alan}`;
            });
            uye.querySelector('[data-uye-kaldir]').hidden = false;
        });
        ekle.disabled = satirlar.length >= sinir;
    }

    async function onizle(iptal) {
        try {
            const yanit = await fetch(form.dataset.onizlemeUrl, {
                method: 'POST', body: new FormData(form), signal: iptal,
                headers: { Accept: 'application/json' },
            });
            if (iptal.aborted) return;
            if (yanit.status === 422) {
                durum.textContent = 'Önizleme için şablon alanlarını ve komisyon listesini kontrol edin. Son geçerli metin gösteriliyor.';
                return;
            }
            if (!yanit.ok || yanit.redirected) throw new Error();
            const metinler = await yanit.json();
            if (iptal.aborted) return;
            for (const alan of alanlar) alan.textContent = metinler[alan.dataset.onizleme];
            durum.textContent = '';
        } catch {
            if (!iptal.aborted) durum.textContent = 'Önizleme güncellenemedi. Son geçerli metin gösteriliyor.';
        }
    }

    function onizlemePlanla() {
        clearTimeout(zamanlayici);
        istek?.abort();
        istek = new AbortController();
        const iptal = istek.signal;
        zamanlayici = setTimeout(() => onizle(iptal), 350);
    }

    ekle.addEventListener('click', () => {
        if (uyeler.children.length >= sinir) return;
        uyeler.append(taslak.content.cloneNode(true));
        uyeleriNumarala();
        uyeler.lastElementChild.querySelector('input').focus();
        onizlemePlanla();
    });

    uyeler.addEventListener('click', olay => {
        const dugme = olay.target.closest('[data-uye-kaldir]');
        if (!dugme) return;
        const uye = dugme.closest('[data-uye]');
        const sonraki = uye.nextElementSibling ?? uye.previousElementSibling;
        uye.remove();
        uyeleriNumarala();
        (sonraki?.querySelector('input') ?? ekle).focus();
        onizlemePlanla();
    });

    form.addEventListener('input', olay => {
        const alan = olay.target;
        if (alan.matches('[data-alan="Baskan"]') && alan.value === 'true') {
            for (const gorev of uyeler.querySelectorAll('[data-alan="Baskan"]')) {
                if (gorev !== alan) gorev.value = 'false';
            }
        }
        onizlemePlanla();
    });
    uyeleriNumarala();
    ekle.hidden = false;
})();
