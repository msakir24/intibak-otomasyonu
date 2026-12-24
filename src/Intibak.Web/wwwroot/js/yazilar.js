for (const button of document.querySelectorAll("[data-grup-sec]")) {
    const items = [...button.closest("section").querySelectorAll('input[form="ust-yazi"]')];
    const update = () => {
        button.textContent = items.every(i => i.checked) ? "Seçimi kaldır" : "Hazır kararları seç";
    };
    button.hidden = false;
    button.addEventListener("click", () => {
        const check = !items.every(i => i.checked);
        for (const item of items) item.checked = check;
        update();
    });
    for (const item of items) item.addEventListener("change", update);
    update();
}
