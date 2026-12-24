// Yaz okulu görüşleri: "Uygun değil" seçilince boş gerekçeye ön kontrolün önerisi yazılır; üye değiştirebilir. Öneri
// değiştirilmeden başka görüşe geçilirse silinir ki "Uygun" görüşle birlikte kaydedilmesin.
for (const alan of document.querySelectorAll("[data-gorus]")) {
    const secim = alan.querySelector("[data-gorus-secim]");
    const gerekce = alan.querySelector("[data-gerekce]");
    const oneri = gerekce.dataset.oneri;
    if (!oneri) continue;
    secim.addEventListener("change", () => {
        if (secim.value === "UygunDegil") {
            if (gerekce.value.trim() === "") gerekce.value = oneri;
        } else if (gerekce.value === oneri) {
            gerekce.value = "";
        }
    });
}
