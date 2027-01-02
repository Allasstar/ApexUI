const instances = new Map();
let nextHandle = 1;

const isMac = detectMacPlatform();

function detectMacPlatform() {
    try {
        if (navigator.userAgentData && typeof navigator.userAgentData.platform === "string") {
            return /mac/i.test(navigator.userAgentData.platform);
        }
        return /Mac|iPhone|iPad|iPod/i.test(navigator.platform || navigator.userAgent || "");
    } catch {
        return false;
    }
}

export function isMacPlatform() {
    return isMac;
}

export function prefersTouch() {
    return window.matchMedia?.("(pointer: coarse)").matches ?? false;
}

function getEmscriptenGL() {
    try {
        const runtime = typeof globalThis.getDotnetRuntime === "function"
            ? globalThis.getDotnetRuntime(0)
            : null;
        return runtime?.Module?.GL ?? null;
    } catch {
        return null;
    }
}

function packModifiers(e) {
    return (e.shiftKey ? 1 : 0)
        | (e.ctrlKey ? 2 : 0)
        | (e.altKey ? 4 : 0)
        | (e.metaKey ? 8 : 0);
}

function isPrimaryModifier(e) {
    return isMac ? e.metaKey : e.ctrlKey;
}

function shouldPreventKeyDefault(e) {
    switch (e.code) {
        case "Tab":
        case "Backspace":
        case "Space":
        case "ArrowUp":
        case "ArrowDown":
        case "ArrowLeft":
        case "ArrowRight":
        case "Home":
        case "End":
        case "PageUp":
        case "PageDown":
            return true;
    }

    if (e.ctrlKey || e.metaKey) {
        switch (e.code) {
            case "KeyA":
            case "KeyD":
            case "KeyE":
            case "KeyG":
            case "KeyK":
            case "KeyO":
            case "KeyP":
            case "KeyS":
            case "KeyY":
            case "KeyZ":
            case "Equal":
            case "Minus":
            case "Digit0":
            case "BracketLeft":
            case "BracketRight":
                return true;
        }
    }

    return false;
}

function isPrintableKey(e) {
    if (e.ctrlKey || e.metaKey || e.altKey) return false;
    if (!e.key || e.key === "Dead" || e.key === "Process" || e.key === "Unidentified") return false;
    return Array.from(e.key).length === 1;
}

const WEBGL_ATTRIBUTES = {
    alpha: true,
    depth: false,
    stencil: true,
    antialias: true,
    premultipliedAlpha: true,
    preserveDrawingBuffer: false,
    powerPreference: "high-performance",
    majorVersion: 2,
    minorVersion: 0,
    enableExtensionsByDefault: true,
};

function tryInitWebGl(state, canvas) {
    const emscriptenGL = getEmscriptenGL();
    if (!emscriptenGL) return false;

    const gl = canvas.getContext("webgl2", WEBGL_ATTRIBUTES);
    if (!gl) return false;

    const glHandle = emscriptenGL.registerContext(gl, WEBGL_ATTRIBUTES);
    if (!glHandle || !emscriptenGL.makeContextCurrent(glHandle)) {
        if (glHandle) emscriptenGL.deleteContext(glHandle);
        return false;
    }

    state.emscriptenGL = emscriptenGL;
    state.gl = gl;
    state.glHandle = glHandle;
    state.isWebGl = true;
    state.contextLost = false;
    return true;
}

function init2D(state, canvas) {
    const ctx = canvas.getContext("2d", { alpha: false });
    if (!ctx) {
        throw new Error("Failed to acquire 2D canvas context.");
    }
    state.ctx = ctx;
    state.isWebGl = false;
    state.gl = null;
    state.glHandle = 0;
    state.emscriptenGL = null;
    state.imageData = null;
    state.imageDataView = null;
}

export function attach(canvasId, preferWebGl, onFrame, onResize, onPointer, onWheel, onKey, onText, onTimer, onUnload) {
    const canvas = document.getElementById(canvasId);
    if (!canvas) {
        throw new Error(`ApexUI canvas element '${canvasId}' was not found.`);
    }

    const handle = nextHandle++;
    const state = {
        canvas,
        ctx: null,
        gl: null,
        glHandle: 0,
        emscriptenGL: null,
        isWebGl: false,
        contextLost: false,
        onFrame,
        onResize,
        onPointer,
        onWheel,
        onKey,
        onText,
        onTimer,
        onUnload,
        onPaste: null,
        onCopyOrCut: null,
        onDropReady: null,
        onTouch: null,
        onInsets: null,
        keyboardInput: null,
        keyboardHeight: 0,
        droppedFiles: [],
        onContextLost: null,
        onContextRestored: null,
        lastClipboardText: "",
        clipboardHandledInKeyDown: false,
        lastPasteModifiers: null,
        imageData: null,
        imageDataView: null,
        rafPending: false,
        detached: false,
        width: 0,
        height: 0,
        dpr: window.devicePixelRatio || 1,
        timers: new Map(),
        nextTimerId: 1,
        canvasCleanup: [],
        windowCleanup: [],
        resizeObserver: null,
    };

    if (!preferWebGl || !tryInitWebGl(state, canvas)) {
        init2D(state, canvas);
    }

    const toSurfaceCoords = (e) => {
        const rect = state.canvas.getBoundingClientRect();
        const scaleX = rect.width > 0 ? state.canvas.width / rect.width : state.dpr;
        const scaleY = rect.height > 0 ? state.canvas.height / rect.height : state.dpr;
        return [
            (e.clientX - rect.left) * scaleX,
            (e.clientY - rect.top) * scaleY,
        ];
    };

    // Phases match ApexUI's TouchPhase.
    const sendTouch = (e, phase) => {
        if (e.pointerType !== "touch" || !state.onTouch) return false;
        const [x, y] = toSurfaceCoords(e);
        state.onTouch((e.pointerId << 2) | phase, x, y);
        return true;
    };

    // Stops the mouse events a browser makes up after a touch: they would move focus from the keyboard's field to the canvas.
    const handleTouchEnd = (e) => {
        if (e.cancelable) e.preventDefault();
    };

    const handlePointerMove = (e) => {
        if (sendTouch(e, 1)) return;
        const [x, y] = toSurfaceCoords(e);
        onPointer(0 | (packModifiers(e) << 4), x, y);
    };

    const handlePointerDown = (e) => {
        e.preventDefault();
        if (!state.keyboardInput) state.canvas.focus({ preventScroll: true });
        try { state.canvas.setPointerCapture(e.pointerId); } catch {}
        if (sendTouch(e, 0)) return;
        const [x, y] = toSurfaceCoords(e);
        onPointer(1 | ((e.button & 3) << 2) | (packModifiers(e) << 4), x, y);
    };

    const handlePointerUp = (e) => {
        try {
            if (state.canvas.hasPointerCapture(e.pointerId)) {
                state.canvas.releasePointerCapture(e.pointerId);
            }
        } catch {}
        if (sendTouch(e, 2)) return;
        const [x, y] = toSurfaceCoords(e);
        onPointer(2 | ((e.button & 3) << 2) | (packModifiers(e) << 4), x, y);
    };

    const handlePointerCancel = (e) => {
        try {
            if (state.canvas.hasPointerCapture(e.pointerId)) {
                state.canvas.releasePointerCapture(e.pointerId);
            }
        } catch {}
        if (sendTouch(e, 3)) return;
        const [x, y] = toSurfaceCoords(e);
        onPointer(3 | ((e.button & 3) << 2) | (packModifiers(e) << 4), x, y);
    };

    const handleContextMenu = (e) => {
        e.preventDefault();
    };

    const handleWheel = (e) => {
        e.preventDefault();
        onWheel(e.deltaX, e.deltaY, (e.deltaMode & 3) | (packModifiers(e) << 4));
    };

    const handleDragOver = (e) => {
        e.preventDefault();
        if (e.dataTransfer) {
            e.dataTransfer.dropEffect = "copy";
        }
    };

    const handleDrop = (e) => {
        e.preventDefault();
        const fileList = e.dataTransfer?.files;
        if (!fileList || fileList.length === 0 || !state.onDropReady) return;

        const [x, y] = toSurfaceCoords(e);
        const files = Array.from(fileList);
        Promise.all(
            files.map(async (file) => ({
                name: file.name || "file",
                type: file.type || "",
                data: new Uint8Array(await file.arrayBuffer()),
            }))
        ).then((loaded) => {
            if (state.detached || loaded.length === 0) return;
            state.droppedFiles = loaded;
            state.onDropReady(x, y, loaded.length);
        }).catch(() => {});
    };

    const handleWebGlContextLost = (e) => {
        e.preventDefault();
        state.contextLost = true;
        if (state.glHandle && state.emscriptenGL) {
            state.emscriptenGL.deleteContext(state.glHandle);
            state.glHandle = 0;
        }
        if (state.onContextLost) {
            state.onContextLost();
        }
    };

    const handleWebGlContextRestored = () => {
        if (state.detached || !state.gl || !state.emscriptenGL) return;
        const glHandle = state.emscriptenGL.registerContext(state.gl, WEBGL_ATTRIBUTES);
        if (glHandle && state.emscriptenGL.makeContextCurrent(glHandle)) {
            state.glHandle = glHandle;
            state.contextLost = false;
            state.gl.viewport(0, 0, state.width, state.height);
            if (state.onContextRestored) {
                state.onContextRestored();
            }
        }
    };

    const handleKeyDown = (e) => {
        if (isKeyboardInput(state, e)) return;
        const primary = isPrimaryModifier(e);

        // Defer Cmd/Ctrl+V to the trusted DOM paste event so we can read OS clipboard synchronously.
        if (primary && !e.altKey && e.code === "KeyV") {
            state.lastPasteModifiers = packModifiers(e);
            return;
        }

        // Let Cmd/Ctrl+C/X also trigger native copy/cut events while executing in the user gesture.
        if (primary && !e.altKey && !e.shiftKey && (e.code === "KeyC" || e.code === "KeyX")) {
            state.clipboardHandledInKeyDown = true;
            onKey(e.code || "", 1 | (packModifiers(e) << 4));
            return;
        }

        if (shouldPreventKeyDefault(e)) {
            e.preventDefault();
        }
        onKey(e.code || "", 1 | (packModifiers(e) << 4));
        if (isPrintableKey(e)) {
            onText(e.key);
        }
    };

    const handleKeyUp = (e) => {
        if (isKeyboardInput(state, e)) return;
        onKey(e.code || "", 0 | (packModifiers(e) << 4));
    };

    const handlePaste = (e) => {
        if (!state.onPaste) return;
        e.preventDefault();
        const text = e.clipboardData?.getData("text/plain") ?? "";
        const mods = state.lastPasteModifiers ?? (isMac ? 8 : 2);
        state.lastPasteModifiers = null;
        state.onPaste(text, mods << 4);
    };

    const handleCopyOrCut = (isCut) => (e) => {
        const alreadyHandled = state.clipboardHandledInKeyDown;
        state.clipboardHandledInKeyDown = false;

        let text = state.lastClipboardText;
        if (!alreadyHandled && state.onCopyOrCut) {
            const produced = state.onCopyOrCut(isCut);
            if (produced !== null && produced !== undefined) {
                text = produced;
                state.lastClipboardText = produced;
            }
        }

        if (text && e.clipboardData) {
            e.preventDefault();
            e.clipboardData.setData("text/plain", text);
        }
    };

    const handleCopy = handleCopyOrCut(false);
    const handleCut = handleCopyOrCut(true);

    const handleCompositionEnd = (e) => {
        if (e.data && e.target !== state.keyboardInput) {
            onText(e.data);
        }
    };

    const handleResize = () => {
        syncSize(handle);
    };

    // The keyboard covers the page without resizing it; only the visual viewport gets smaller.
    const handleViewport = () => {
        const viewport = window.visualViewport;
        const covered = state.keyboardInput && viewport.scale === 1
            ? Math.max(0, window.innerHeight - viewport.height - viewport.offsetTop)
            : 0;
        if (covered === state.keyboardHeight || !state.onInsets) return;
        // Closed by the user. Chrome opens it again on the next touch anywhere while the hidden field has focus.
        if (covered === 0 && state.keyboardInput) {
            hideKeyboard(handle);
            return;
        }
        state.keyboardHeight = covered;
        state.onInsets(covered * state.dpr);
    };

    const handleUnload = () => {
        if (!state.detached) {
            onUnload();
        }
    };

    state.bindCanvas = (targetCanvas) => {
        for (const fn of state.canvasCleanup) fn();
        state.canvasCleanup.length = 0;

        if (!targetCanvas.hasAttribute("tabindex")) {
            targetCanvas.tabIndex = 0;
        }
        targetCanvas.style.outline = "none";
        targetCanvas.style.touchAction = "none";

        targetCanvas.addEventListener("pointermove", handlePointerMove);
        targetCanvas.addEventListener("pointerdown", handlePointerDown);
        targetCanvas.addEventListener("pointerup", handlePointerUp);
        targetCanvas.addEventListener("pointercancel", handlePointerCancel);
        targetCanvas.addEventListener("touchend", handleTouchEnd, { passive: false });
        targetCanvas.addEventListener("contextmenu", handleContextMenu);
        targetCanvas.addEventListener("wheel", handleWheel, { passive: false });
        targetCanvas.addEventListener("dragover", handleDragOver);
        targetCanvas.addEventListener("drop", handleDrop);
        targetCanvas.addEventListener("webglcontextlost", handleWebGlContextLost);
        targetCanvas.addEventListener("webglcontextrestored", handleWebGlContextRestored);

        if (state.resizeObserver) {
            state.resizeObserver.disconnect();
            state.resizeObserver.observe(targetCanvas);
        }

        state.canvasCleanup.push(() => {
            targetCanvas.removeEventListener("pointermove", handlePointerMove);
            targetCanvas.removeEventListener("pointerdown", handlePointerDown);
            targetCanvas.removeEventListener("pointerup", handlePointerUp);
            targetCanvas.removeEventListener("pointercancel", handlePointerCancel);
            targetCanvas.removeEventListener("touchend", handleTouchEnd);
            targetCanvas.removeEventListener("contextmenu", handleContextMenu);
            targetCanvas.removeEventListener("wheel", handleWheel);
            targetCanvas.removeEventListener("dragover", handleDragOver);
            targetCanvas.removeEventListener("drop", handleDrop);
            targetCanvas.removeEventListener("webglcontextlost", handleWebGlContextLost);
            targetCanvas.removeEventListener("webglcontextrestored", handleWebGlContextRestored);
        });
    };

    state.resizeObserver = typeof ResizeObserver !== "undefined"
        ? new ResizeObserver(handleResize)
        : null;

    state.bindCanvas(canvas);

    window.addEventListener("keydown", handleKeyDown);
    window.addEventListener("keyup", handleKeyUp);
    window.addEventListener("paste", handlePaste);
    window.addEventListener("copy", handleCopy);
    window.addEventListener("cut", handleCut);
    window.addEventListener("compositionend", handleCompositionEnd);
    window.addEventListener("resize", handleResize);
    window.addEventListener("pagehide", handleUnload);
    window.visualViewport?.addEventListener("resize", handleViewport);
    state.updateKeyboardHeight = handleViewport;

    state.windowCleanup.push(() => {
        window.removeEventListener("keydown", handleKeyDown);
        window.removeEventListener("keyup", handleKeyUp);
        window.removeEventListener("paste", handlePaste);
        window.removeEventListener("copy", handleCopy);
        window.removeEventListener("cut", handleCut);
        window.removeEventListener("compositionend", handleCompositionEnd);
        window.removeEventListener("resize", handleResize);
        window.removeEventListener("pagehide", handleUnload);
        window.visualViewport?.removeEventListener("resize", handleViewport);
        hideKeyboard(handle);
        if (state.resizeObserver) state.resizeObserver.disconnect();
    });

    instances.set(handle, state);
    return handle;
}

export function setClipboardHandlers(handle, onPaste, onCopyOrCut) {
    const state = instances.get(handle);
    if (!state || state.detached) return;
    state.onPaste = onPaste;
    state.onCopyOrCut = onCopyOrCut;
}

export function setTouchHandlers(handle, onTouch, onInsets) {
    const state = instances.get(handle);
    if (!state || state.detached) return;
    state.onTouch = onTouch;
    state.onInsets = onInsets;
}

// Keys that arrive as an edit of the hidden field. Android sends them without a usable key code.
function isKeyboardInput(state, e) {
    if (!state.keyboardInput || e.target !== state.keyboardInput) return false;
    return e.isComposing || e.keyCode === 229 || isPrintableKey(e) || e.key === "Backspace" || e.key === "Enter";
}

// Browsers open the keyboard only for a real field, so an invisible one takes what is typed. Its text is compared
// before and after each edit, which also covers suggestions and corrections that replace a word.
// The two leading spaces leave Backspace something to delete.
const KEYBOARD_START = "  ";

export function showKeyboard(handle, inputMode, isMultiLine, isPassword) {
    const state = instances.get(handle);
    if (!state || state.detached || !prefersTouch()) return;

    const previous = state.keyboardInput;
    const input = document.createElement(isPassword ? "input" : "textarea");
    if (isPassword) input.type = "password";
    // The number keyboards of an iPhone have no minus sign.
    input.inputMode = isMac ? "text" : inputMode;
    input.enterKeyHint = isMultiLine ? "enter" : "done";
    input.autocomplete = "off";
    input.autocapitalize = "off";
    input.setAttribute("autocorrect", "off");
    input.setAttribute("aria-hidden", "true");
    // At the top so the page is not scrolled to it, and with a font too large for iOS to zoom in on.
    input.style.cssText = "position:fixed;top:0;left:0;width:1px;height:1px;opacity:0;border:0;padding:0;font-size:16px;pointer-events:none";
    input.value = KEYBOARD_START;

    const press = (code) => {
        state.onKey(code, 1);
        state.onKey(code, 0);
    };
    const done = () => {
        press("Enter");
        if (!isMultiLine) hideKeyboard(handle);
    };

    let last = KEYBOARD_START;
    input.addEventListener("input", (e) => {
        const before = Array.from(last);
        const after = Array.from(input.value);
        let same = 0;
        while (same < before.length && same < after.length && before[same] === after[same]) same++;
        last = input.value;
        for (let i = before.length; i > same; i--) press("Backspace");
        const typed = after.slice(same).join("").split("\n");
        typed.forEach((line, i) => {
            if (i > 0) done();
            if (line) state.onText(line);
        });
        if (!e.isComposing && input.value.length < KEYBOARD_START.length) input.value = last = KEYBOARD_START;
    });
    // A single-line field reports Enter only as a key.
    if (isPassword) {
        input.addEventListener("keydown", (e) => {
            if (e.key === "Enter") done();
        });
    }

    document.body.appendChild(input);
    state.keyboardInput = input;
    input.focus({ preventScroll: true });
    input.setSelectionRange(input.value.length, input.value.length);
    previous?.remove();
}

export function hideKeyboard(handle) {
    const state = instances.get(handle);
    const input = state?.keyboardInput;
    if (!input) return;
    state.keyboardInput = null;
    input.remove();
    if (state.detached) return;
    state.canvas.focus({ preventScroll: true });
    state.updateKeyboardHeight();
}

export function setDropHandlers(handle, onDropReady) {
    const state = instances.get(handle);
    if (!state || state.detached) return;
    state.onDropReady = onDropReady;
}

export function getDropFileName(handle, index) {
    const state = instances.get(handle);
    return state?.droppedFiles?.[index]?.name ?? "file";
}

export function getDropFileType(handle, index) {
    const state = instances.get(handle);
    return state?.droppedFiles?.[index]?.type ?? "";
}

export function getDropFileData(handle, index) {
    const state = instances.get(handle);
    return state?.droppedFiles?.[index]?.data ?? new Uint8Array(0);
}

export function clearDropQueue(handle) {
    const state = instances.get(handle);
    if (state) state.droppedFiles = [];
}

export function setGlContextHandlers(handle, onContextLost, onContextRestored) {
    const state = instances.get(handle);
    if (!state || state.detached) return;
    state.onContextLost = onContextLost;
    state.onContextRestored = onContextRestored;
}

export function isWebGl(handle) {
    const state = instances.get(handle);
    return Boolean(state && state.isWebGl && !state.contextLost);
}

export function makeGlCurrent(handle) {
    const state = instances.get(handle);
    if (!state || state.detached || !state.isWebGl || state.contextLost || !state.emscriptenGL || !state.glHandle) {
        return false;
    }
    const ok = state.emscriptenGL.makeContextCurrent(state.glHandle);
    if (ok && state.gl && state.width > 0 && state.height > 0) {
        state.gl.viewport(0, 0, state.width, state.height);
    }
    return ok;
}

export function getGlInfo(handle) {
    const state = instances.get(handle);
    if (!state || !state.gl || state.contextLost) return 0;
    const samples = state.gl.getParameter(state.gl.SAMPLES) || 0;
    const stencil = state.gl.getParameter(state.gl.STENCIL_BITS) || 8;
    return ((samples & 0xFF) << 8) | (stencil & 0xFF);
}

export function fallbackTo2D(handle) {
    const state = instances.get(handle);
    if (!state || state.detached) return false;
    if (!state.isWebGl && state.ctx) return true;

    if (state.glHandle && state.emscriptenGL) {
        state.emscriptenGL.deleteContext(state.glHandle);
        state.glHandle = 0;
    }

    // A canvas locked to WebGL2 cannot acquire a 2D context; replace it in-place with an identical clone.
    const oldCanvas = state.canvas;
    const replacement = oldCanvas.cloneNode(false);
    replacement.width = oldCanvas.width;
    replacement.height = oldCanvas.height;
    if (oldCanvas.parentNode) {
        oldCanvas.parentNode.replaceChild(replacement, oldCanvas);
    }
    state.canvas = replacement;
    state.bindCanvas(replacement);

    try {
        init2D(state, replacement);
        return true;
    } catch {
        return false;
    }
}

export function syncSize(handle) {
    const state = instances.get(handle);
    if (!state || state.detached) return;

    const rect = state.canvas.getBoundingClientRect();
    const dpr = window.devicePixelRatio || 1;
    const width = Math.max(1, Math.round(rect.width * dpr));
    const height = Math.max(1, Math.round(rect.height * dpr));

    if (width === state.width && height === state.height && dpr === state.dpr) return;

    state.width = width;
    state.height = height;
    state.dpr = dpr;
    state.canvas.width = width;
    state.canvas.height = height;
    state.imageData = null;
    state.imageDataView = null;

    if (state.isWebGl && state.gl && !state.contextLost) {
        state.gl.viewport(0, 0, width, height);
    }

    state.onResize(width, height, dpr);
}

export function detach(handle) {
    const state = instances.get(handle);
    if (!state) return;

    state.detached = true;
    for (const nativeId of state.timers.values()) {
        clearInterval(nativeId);
    }
    state.timers.clear();

    if (state.glHandle && state.emscriptenGL) {
        state.emscriptenGL.deleteContext(state.glHandle);
        state.glHandle = 0;
    }

    for (const fn of state.canvasCleanup) fn();
    state.canvasCleanup.length = 0;
    for (const fn of state.windowCleanup) fn();
    state.windowCleanup.length = 0;

    instances.delete(handle);
}

export function requestFrame(handle) {
    const state = instances.get(handle);
    if (!state || state.detached || state.rafPending) return;

    state.rafPending = true;
    requestAnimationFrame((timestampMs) => {
        state.rafPending = false;
        if (!state.detached) {
            state.onFrame(timestampMs);
        }
    });
}

export function blit2D(handle, width, height, pixels) {
    const state = instances.get(handle);
    if (!state || state.detached || !state.ctx) return;

    if (!state.imageData || state.imageData.width !== width || state.imageData.height !== height) {
        state.imageData = state.ctx.createImageData(width, height);
        state.imageDataView = new Uint8Array(
            state.imageData.data.buffer,
            state.imageData.data.byteOffset,
            state.imageData.data.byteLength
        );
    }

    pixels.copyTo(state.imageDataView);
    state.ctx.putImageData(state.imageData, 0, 0);
}

export function setTitle(title) {
    document.title = title;
}

export function setCursor(handle, cssCursor) {
    const state = instances.get(handle);
    if (!state || state.detached) return;
    state.canvas.style.cursor = cssCursor;
}

export function setMinimumSize(handle, width, height) {
    const state = instances.get(handle);
    if (!state || state.detached) return;
    state.canvas.style.minWidth = width > 0 ? `${width}px` : "";
    state.canvas.style.minHeight = height > 0 ? `${height}px` : "";
}

export function startTimer(handle, intervalMs) {
    const state = instances.get(handle);
    if (!state || state.detached) return 0;

    const timerId = state.nextTimerId++;
    const nativeId = setInterval(() => {
        if (!state.detached) {
            state.onTimer(timerId);
        }
    }, intervalMs);

    state.timers.set(timerId, nativeId);
    return timerId;
}

export function stopTimer(handle, timerId) {
    const state = instances.get(handle);
    if (!state) return;

    const nativeId = state.timers.get(timerId);
    if (nativeId !== undefined) {
        clearInterval(nativeId);
        state.timers.delete(timerId);
    }
}

export function writeClipboard(handle, text) {
    const state = instances.get(handle);
    if (state && !state.detached) {
        state.lastClipboardText = text;
    }
    if (navigator.clipboard && navigator.clipboard.writeText) {
        navigator.clipboard.writeText(text).catch(() => {});
    }
}

export function nowMs() {
    return performance.now();
}
