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

// The overview of the controls: a field that leaves only the names and the cards with what is written in it
(function () {
    const field = document.getElementById("find-control");
    if (!field) return;
    const cards = [...document.querySelectorAll("[data-find]")].map(card => ({ card, name: document.querySelector(`.index li a[href="${card.getAttribute("href")}"]`)?.parentElement, text: card.dataset.find.toLowerCase() }));
    const found = document.querySelector(".found");
    const find = () => {
        const words = field.value.toLowerCase().split(/\s+/).filter(word => word);
        let count = 0;
        for (const { card, name, text } of cards) {
            card.hidden = !words.every(word => text.includes(word));
            if (name) name.hidden = card.hidden;
            count += card.hidden ? 0 : 1;
        }
        for (const group of document.querySelectorAll(".overview .group")) group.hidden = !group.querySelector("[data-find]:not([hidden])");
        document.querySelector(".index").classList.toggle("is-found", words.length > 0);
        for (const group of document.querySelectorAll(".index-group")) group.hidden = !group.querySelector("li:not([hidden])");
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

// The row of screens on the front page scrolls by itself under a finger or a trackpad. Here are its keys, its two buttons, and the name of the screen in the middle.
(function () {
    const row = document.querySelector(".screen-row");
    if (!row) return;
    const screens = [...row.children];
    const names = [...document.querySelectorAll(".screen-names a")];
    const less = matchMedia("(prefers-reduced-motion: reduce)");
    const create = (kind, className) => Object.assign(document.createElement(kind), { className });
    const place = create("span", "screen-place");
    const heard = create("span", "visually-hidden"); // For a screen reader, which hears only where the row comes to rest
    place.setAttribute("aria-hidden", "true");
    heard.setAttribute("role", "status");

    // The one in the middle, the one that somebody has chosen while the row is on its way to it or -1, and the one that a screen reader has heard of
    let current = -1, wanted = -1, said = 0;
    let isHeld = false, timer = 0;

    const middle = screen => screen.offsetLeft + (screen.offsetWidth / 2) - (row.clientWidth / 2);
    const createKey = (name, icon, step) => {
        const key = create("button", "screen-key");
        key.type = "button";
        key.setAttribute("aria-label", name);
        key.innerHTML = `<i class="bi ${icon}" aria-hidden="true"></i>`;
        key.addEventListener("click", () => go(current + step));
        return key;
    };
    const back = createKey("Previous screen", "bi-chevron-left", -1);
    const next = createKey("Next screen", "bi-chevron-right", 1);
    const show = index => {
        if (index === current) return;
        current = index;
        names.forEach((name, i) => i === index ? name.setAttribute("aria-current", "true") : name.removeAttribute("aria-current"));
        screens.forEach((screen, i) => screen.classList.toggle("is-aside", i !== index));
        back.setAttribute("aria-disabled", index === 0);
        next.setAttribute("aria-disabled", index === screens.length - 1);
        place.textContent = `${index + 1} of ${screens.length}`;
    };
    const find = () => {
        const distances = screens.map(screen => Math.abs(middle(screen) - row.scrollLeft));
        show(distances.indexOf(Math.min(...distances)));
    };

    // The row rests when it has not moved for a moment and no finger is on it
    const wait = () => {
        clearTimeout(timer);
        timer = setTimeout(() => {
            if (isHeld) return;
            wanted = -1;
            find();
            if (current === said) return;
            said = current;
            heard.textContent = `${place.textContent}: ${names[current].textContent}`;
        }, 200);
    };
    const go = (index, isInstant = less.matches) => {
        wanted = Math.max(0, Math.min(screens.length - 1, index));
        const isFar = Math.abs(middle(screens[wanted]) - row.scrollLeft) > 2.5 * screens[0].offsetWidth; // It would glide for seconds, and load all pictures between
        show(wanted);
        row.scrollTo({ left: middle(screens[wanted]), behavior: isInstant || isFar ? "instant" : "smooth" });
        wait();
    };

    row.addEventListener("scroll", () => {
        if (wanted < 0) find();
        wait();
    }, { passive: true });
    for (const kind of ["pointerdown", "wheel", "touchstart"]) row.addEventListener(kind, () => wanted = -1, { passive: true }); // The hand has it now
    row.addEventListener("touchstart", () => isHeld = true, { passive: true });
    for (const kind of ["touchend", "touchcancel"]) row.addEventListener(kind, e => { isHeld = e.touches.length > 0; wait(); }, { passive: true });
    row.addEventListener("keydown", e => {
        const index = { ArrowLeft: current - 1, ArrowRight: current + 1, Home: 0, End: screens.length - 1 }[e.key];
        if (index === undefined || e.target !== row || e.altKey || e.ctrlKey || e.metaKey) return;
        e.preventDefault();
        go(index);
    });
    names.forEach((name, i) => name.addEventListener("click", e => { e.preventDefault(); go(i); }));
    screens.forEach((screen, i) => screen.querySelector(".window").addEventListener("click", () => go(i)));

    // In another size the same screen stays in the middle
    let size = "";
    const sizes = new ResizeObserver(() => {
        const before = size;
        size = `${row.clientWidth} ${screens[0].offsetWidth}`;
        if (before !== "" && before !== size) go(wanted < 0 ? current : wanted, true);
    });
    sizes.observe(row);
    sizes.observe(screens[0]);

    const keys = create("div", "screen-keys");
    keys.append(back, place, next, heard);
    row.closest(".screens").classList.add("has-keys");
    row.after(keys);
    find();
    said = current;
})();
