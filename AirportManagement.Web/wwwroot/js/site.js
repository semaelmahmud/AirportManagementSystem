// =====================================================================
// Airport Management — ortak arayüz davranışları
// Bu dosya yalnızca GÖRSEL etkileşimleri yönetir (iş mantığı yok).
// =====================================================================
(function () {
    "use strict";

    // 1) Sayfa kaydırılınca navbar camlaşır (blur + koyu zemin)
    const navbar = document.querySelector(".am-navbar");
    const onScroll = () => navbar && navbar.classList.toggle("is-scrolled", window.scrollY > 24);
    window.addEventListener("scroll", onScroll, { passive: true });
    onScroll();

    // 2) Bölümler ekrana girdikçe yumuşakça belirir
    const revealItems = document.querySelectorAll(".am-reveal");
    if ("IntersectionObserver" in window) {
        const observer = new IntersectionObserver((entries) => {
            entries.forEach((entry) => {
                if (entry.isIntersecting) {
                    entry.target.classList.add("is-visible");
                    observer.unobserve(entry.target);
                }
            });
        }, { threshold: 0.12 });
        revealItems.forEach((el) => observer.observe(el));
    } else {
        revealItems.forEach((el) => el.classList.add("is-visible"));
    }

    // 3) Sekme grupları (Tek yön / Gidiş-dönüş, Kalkış / Varış)
    document.querySelectorAll("[data-am-tabs]").forEach((group) => {
        group.addEventListener("click", (e) => {
            const btn = e.target.closest("button");
            if (!btn) return;
            group.querySelectorAll("button").forEach((b) => b.classList.remove("is-active"));
            btn.classList.add("is-active");
            const target = group.getAttribute("data-am-tabs");
            document.dispatchEvent(new CustomEvent("am:tab", { detail: { group: target, value: btn.dataset.value } }));
        });
    });

    // 4) Gidiş-dönüş seçilince dönüş tarihi alanı görünür
    document.addEventListener("am:tab", (e) => {
        if (e.detail.group !== "trip") return;
        const ret = document.getElementById("am-return-field");
        if (ret) ret.classList.toggle("d-none", e.detail.value !== "round");
    });

    // 5) Kalkış / varış şehirlerini yer değiştir
    const swap = document.getElementById("am-swap");
    if (swap) {
        swap.addEventListener("click", () => {
            const from = document.getElementById("am-from");
            const to = document.getElementById("am-to");
            if (!from || !to) return;
            [from.value, to.value] = [to.value, from.value];
        });
    }

    // 6) Dil seçimi: TR / EN / AR — Arapça seçilince sayfa sağdan sola (RTL) döner.
    //    Not: Metinlerin çevirisi Aşama 7'de .resx kaynak dosyalarıyla eklenecek;
    //    şu an yalnızca yön (RTL/LTR) ve dil kodu değişir.
    const html = document.documentElement;
    const applyLang = (lang) => {
        html.lang = lang;
        html.dir = lang === "ar" ? "rtl" : "ltr";
        // Bootstrap'in sağdan sola sürümüne geç (ızgara, boşluklar, hizalamalar ters döner)
        const bs = document.getElementById("bs-css");
        if (bs) {
            const rtlHref = bs.dataset.rtl, ltrHref = bs.dataset.ltr;
            const want = html.dir === "rtl" ? rtlHref : ltrHref;
            if (want && bs.getAttribute("href") !== want) bs.setAttribute("href", want);
        }
        document.querySelectorAll(".am-lang button").forEach((b) =>
            b.classList.toggle("is-active", b.dataset.lang === lang));
        try { localStorage.setItem("am-lang", lang); } catch { /* depolama kapalı olabilir */ }
    };
    document.querySelectorAll(".am-lang button").forEach((b) =>
        b.addEventListener("click", () => applyLang(b.dataset.lang)));
    try {
        const saved = localStorage.getItem("am-lang");
        if (saved) applyLang(saved);
    } catch { /* yok say */ }
})();
