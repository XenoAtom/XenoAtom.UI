// The scripts of the website. Every page also works without them.

// On a small screen the search is in the menu, so its button in the bar opens the menu and goes there
document.getElementById("search-key")?.addEventListener("click", () => {
    bootstrap.Collapse.getOrCreateInstance("#site-menu", { toggle: false }).show();
    document.getElementById("search-input").focus();
});

// From the field of the search into what it has found. Inside the list, Bootstrap has the arrow keys
document.getElementById("search-input")?.addEventListener("keydown", e => {
    const first = e.key === "ArrowDown" && document.querySelector("#search-results.show a");
    if (!first) return;
    e.preventDefault();
    first.focus();
});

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

// A picture that has a moving one shows it while somebody can see it, with a button that stops it. Who wants less motion can start it.
(function () {
    const less = matchMedia("(prefers-reduced-motion: reduce)");
    const places = new Map();
    for (const picture of document.querySelectorAll("img[data-moving]")) {
        const place = picture.closest(".stand, .motion");
        places.set(place, [...(places.get(place) ?? []), picture]);
    }
    for (const [place, pictures] of places) {
        const button = document.createElement("button");
        let isRunning = !less.matches, isSeen = false;
        const show = () => {
            for (const picture of pictures) {
                const isShown = picture.offsetParent !== null; // The other one belongs to the other mode
                const moves = isRunning && isSeen && isShown;
                if (moves === picture.classList.contains("moves")) continue;
                picture.classList.toggle("moves", moves);
                if (moves) {
                    picture.dataset.still = picture.srcset;
                    picture.srcset = picture.dataset.moving;
                } else {
                    picture.srcset = picture.dataset.still;
                }
            }
            button.dataset.state = isRunning ? "runs" : "stands";
            button.textContent = isRunning ? "Stop" : "Play";
            button.setAttribute("aria-label", isRunning ? "Stop the moving picture" : "Play the moving picture");
        };
        button.type = "button";
        button.className = "motion-key";
        button.addEventListener("click", () => { isRunning = !isRunning; show(); });
        less.addEventListener("change", () => { isRunning = !less.matches; show(); });
        place.append(button);
        new IntersectionObserver(entries => { isSeen = entries.at(-1).isIntersecting; show(); }, { threshold: .3 }).observe(place);
        new MutationObserver(show).observe(document.documentElement, { attributes: true, attributeFilter: ["data-bs-theme", "data-theme", "class"] });
        show();
    }
})();
