// The scripts of the website. Every page also works without them.

// The overview of the controls: a field that leaves only the cards with what is written in it
(function () {
    const field = document.getElementById("find-control");
    if (!field) return;
    const cards = [...document.querySelectorAll("[data-find]")].map(card => ({ card, text: card.dataset.find.toLowerCase() }));
    const found = document.querySelector(".found");
    const find = () => {
        const words = field.value.toLowerCase().split(/\s+/).filter(word => word);
        let count = 0;
        for (const { card, text } of cards) {
            card.hidden = !words.every(word => text.includes(word));
            count += card.hidden ? 0 : 1;
        }
        for (const group of document.querySelectorAll(".overview .group")) group.hidden = !group.querySelector("[data-find]:not([hidden])");
        found.textContent = words.length === 0 ? "" : count === 0 ? "None. Try another word" : `${count} of ${cards.length}`;
    };
    field.parentElement.hidden = false;
    field.addEventListener("input", find);
    find(); // The browser keeps the text when somebody comes back
})();

// A long menu shows the page that is open
(function () {
    const here = document.querySelector(".page-menu [aria-current]");
    for (let menu = here?.parentElement; menu; menu = menu.parentElement) {
        if (menu.scrollHeight > menu.clientHeight + 1 && getComputedStyle(menu).overflowY !== "visible") {
            if (menu === document.documentElement || menu === document.body) return;
            const place = here.getBoundingClientRect().top - menu.getBoundingClientRect().top;
            if (place > menu.clientHeight - 60) menu.scrollTop += place - (menu.clientHeight / 2);
            return;
        }
    }
})();

// The button that copies a code block shows only a sign, so it says to a screen reader what it does
window.Prism?.hooks.add("complete", ({ element }) => {
    element.closest(".code-toolbar")?.querySelector(".copy-to-clipboard-button")?.setAttribute("aria-label", "Copy the code");
});
