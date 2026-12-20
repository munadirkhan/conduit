// Small interop surface. Everything that can stay in C# does; these are the three
// things the browser is genuinely the only place to answer.

window.conduitTheme = {
    set(theme) {
        document.documentElement.setAttribute('data-theme', theme);
        try { localStorage.setItem('conduit-theme', theme); } catch { /* private mode */ }
    },
    // The component asks for this on first render: the theme is applied from
    // localStorage before Blazor starts, so the component cannot assume a default.
    current() {
        return document.documentElement.getAttribute('data-theme') || 'light';
    },
    init() {
        try {
            const saved = localStorage.getItem('conduit-theme');
            if (saved) { document.documentElement.setAttribute('data-theme', saved); }
        } catch { /* private mode */ }
    }
};

window.conduitCanvas = {
    // Read once when a drag starts, then the component converts viewport coordinates
    // to canvas coordinates in C#. Doing this per pointermove would put an interop
    // round trip on every frame of a drag.
    rect(element) {
        if (!element) { return { left: 0, top: 0, width: 0, height: 0 }; }
        const r = element.getBoundingClientRect();
        return { left: r.left, top: r.top, width: r.width, height: r.height };
    }
};

window.conduitScroll = {
    toBottom(element) {
        if (element) { element.scrollTop = element.scrollHeight; }
    }
};

window.conduitTheme.init();
