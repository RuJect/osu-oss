// ui-osu.js
// An osu!-styled overlay built from real osu! controls.
// Requires CLR access: enable "Allow scripts to use .NET (CLR)" and only run scripts you trust.
//
// osu.ui.overlay() owns the overlay lifecycle, so stopping the script still removes it.
// Setup is split across short timer callbacks to stay inside the per-entry execution limit.

const handle = osu.ui.overlay("Script panel");

const typeNames = [
    ["container", "osu.Framework.Graphics.Containers.Container, osu.Framework"],
    ["flow", "osu.Framework.Graphics.Containers.FillFlowContainer, osu.Framework"],
    ["box", "osu.Framework.Graphics.Shapes.Box, osu.Framework"],
    ["font", "osu.Framework.Graphics.Sprites.FontUsage, osu.Framework"],
    ["colour", "osu.Game.Graphics.OsuColour, osu.Game"],
    ["text", "osu.Game.Graphics.Sprites.OsuSpriteText, osu.Game"],
    ["button", "osu.Game.Graphics.UserInterfaceV2.RoundedButton, osu.Game"],
    ["anchor", "osu.Framework.Graphics.Anchor, osu.Framework"],
    ["axes", "osu.Framework.Graphics.Axes, osu.Framework"],
    ["fill", "osu.Framework.Graphics.Containers.FillDirection, osu.Framework"],
    ["margin", "osu.Framework.Graphics.MarginPadding, osu.Framework"],
    ["vector", "osuTK.Vector2, osuTK"],
];

const types = {};
let colour;

function create(type) {
    return System.Activator.CreateInstance(type);
}

function parse(type, name) {
    return System.Enum.Parse(type, name);
}

function vector(x, y) {
    const v = create(types.vector);
    v.X = x;
    v.Y = y;
    return v;
}

function padding(horizontal, vertical) {
    const p = create(types.margin);
    p.Left = horizontal;
    p.Right = horizontal;
    p.Top = vertical;
    p.Bottom = vertical;
    return p;
}

function font(size, weight) {
    const f = create(types.font);
    return f.With("Torus", size, weight, null, null);
}

function label(text, size, weight, color) {
    const sprite = create(types.text);
    sprite.Text = text;
    sprite.Font = font(size, weight);
    sprite.Colour = color;
    return sprite;
}

function button(text, color, action) {
    const b = create(types.button);
    b.Text = text;
    b.Size = vector(240, 42);
    b.BackgroundColour = color;
    b.Action = action;
    return b;
}

function runSteps(steps) {
    function runNext() {
        const step = steps.shift();

        if (!step)
            return;

        step();

        if (steps.length)
            osu.after(0, runNext);
    }

    runNext();
}

function findIn(node, depth) {
    if (!node || depth < 0)
        return null;

    try {
        if (typeof node.AddContent === "function")
            return node;
    } catch (_) {
    }

    let children;

    try {
        children = node.Children;
    } catch (_) {
        return null;
    }

    if (!children || !children.Count)
        return null;

    for (let i = 0; i < children.Count; i++) {
        const found = findIn(children[i], depth - 1);
        if (found)
            return found;
    }

    return null;
}

function findScriptOverlay(game) {
    try {
        const toolbar = game.Toolbar;
        const anchor = toolbar && toolbar.Parent && toolbar.Parent.Parent;

        if (anchor)
            return findIn(anchor, 3);
    } catch (_) {
    }

    return null;
}

function attach(overlay) {
    // Replace the plain overlay contents with a rounded osu!-style card.
    overlay.Clear();

    let card;
    let layout;
    let status;

    runSteps([
        () => {
            card = create(types.container);
            card.Size = vector(420, 252);
            card.Anchor = parse(types.anchor, "Centre");
            card.Origin = parse(types.anchor, "Centre");
            card.CornerRadius = 12;
            card.Masking = true;

            const background = create(types.box);
            background.RelativeSizeAxes = parse(types.axes, "Both");
            background.Colour = colour.Gray3;
            card.Add(background);

            const accent = create(types.box);
            accent.RelativeSizeAxes = parse(types.axes, "X");
            accent.Width = 1;
            accent.Height = 4;
            accent.Anchor = parse(types.anchor, "TopCentre");
            accent.Origin = parse(types.anchor, "TopCentre");
            accent.Colour = colour.Pink;
            card.Add(accent);
        },
        () => {
            layout = create(types.flow);
            layout.Direction = parse(types.fill, "Vertical");
            layout.AutoSizeAxes = parse(types.axes, "Both");
            layout.Anchor = parse(types.anchor, "Centre");
            layout.Origin = parse(types.anchor, "Centre");
            layout.Spacing = vector(0, 10);
            layout.Padding = padding(26, 22);
            card.Add(layout);

            layout.Add(label("Script panel", 26, "Bold", colour.GrayF));
            layout.Add(label("Built from JavaScript with osu! controls.", 14, "Regular", colour.GrayC));

            status = label("Ready", 14, "Regular", colour.Pink1);
            layout.Add(status);
        },
        () => {
            layout.Add(button("Continue", colour.Pink, () => {
                status.Text = "Action ran from JavaScript";
                osu.log("Continue clicked");
            }));
        },
        () => {
            layout.Add(button("Close", colour.Blue3, () => handle.hide()));
            overlay.Add(card);
            handle.show();
        },
    ]);
}

function showFallback() {
    handle.addLabel("CLR controls are unavailable; using the plain overlay.");
    handle.addButton("Close", () => handle.hide());
    handle.show();
}

function startSearch(game) {
    let attempts = 0;

    const timer = osu.every(100, () => {
        attempts++;

        const overlay = findScriptOverlay(game);

        if (overlay) {
            osu.cancel(timer);
            attach(overlay);
        } else if (attempts >= 50) {
            osu.cancel(timer);
            showFallback();
        }
    });

    if (!timer)
        showFallback();
}

// Keep the script alive so the overlay buttons keep working.
osu.onUpdate(() => {});

const game = internal && internal.game;

if (!game) {
    showFallback();
} else {
    const setupSteps = typeNames.map(([key, name]) => () => {
        const type = osu.type(name);

        if (!type)
            throw new Error("Type not found: " + name);

        types[key] = type;
    });

    setupSteps.push(() => {
        colour = create(types.colour);
    });

    setupSteps.push(() => {
        startSearch(game);
    });

    osu.after(0, () => runSteps(setupSteps));
}
