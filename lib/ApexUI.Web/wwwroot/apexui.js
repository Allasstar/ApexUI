const instances = new Map();
let nextHandle = 1;

function packModifiers(e) {
    return (e.shiftKey ? 1 : 0)
        | (e.ctrlKey ? 2 : 0)
        | (e.altKey ? 4 : 0)
        | (e.metaKey ? 8 : 0);
}

function shouldPreventKeyDefault(e) {
    if (e.code === "Tab" || e.code === "Backspace" || e.code === "Space") return true;
    if (e.code === "ArrowUp" || e.code === "ArrowDown" || e.code === "ArrowLeft" || e.code === "ArrowRight") return true;
    if (e.ctrlKey || e.metaKey) {
        switch (e.code) {
            case "KeyA":
            case "KeyC":
            case "KeyS":
            case "KeyV":
            case "KeyX":
            case "KeyY":
            case "KeyZ":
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

export function attach(canvasId, onFrame, onResize, onPointer, onWheel, onKey, onText, onTimer, onUnload) {
    const canvas = document.getElementById(canvasId);
    if (!canvas) {
        throw new Error(`ApexUI canvas element '${canvasId}' was not found.`);
    }

    if (!canvas.hasAttribute("tabindex")) {
        canvas.tabIndex = 0;
    }
    canvas.style.outline = "none";
    canvas.style.touchAction = "none";

    const ctx = canvas.getContext("2d", { alpha: false });
    if (!ctx) {
        throw new Error("Failed to acquire 2D canvas context.");
    }

    const handle = nextHandle++;
    const state = {
        canvas,
        ctx,
        onFrame,
        onResize,
        onPointer,
        onWheel,
        onKey,
        onText,
        onTimer,
        onUnload,
        imageData: null,
        rafPending: false,
        detached: false,
        width: 0,
        height: 0,
        dpr: window.devicePixelRatio || 1,
        timers: new Map(),
        nextTimerId: 1,
        cleanup: [],
    };

    const toSurfaceCoords = (e) => {
        const rect = canvas.getBoundingClientRect();
        const scaleX = rect.width > 0 ? canvas.width / rect.width : state.dpr;
        const scaleY = rect.height > 0 ? canvas.height / rect.height : state.dpr;
        return [
            (e.clientX - rect.left) * scaleX,
            (e.clientY - rect.top) * scaleY,
        ];
    };

    const handlePointerMove = (e) => {
        const [x, y] = toSurfaceCoords(e);
        onPointer(0 | (packModifiers(e) << 4), x, y);
    };

    const handlePointerDown = (e) => {
        e.preventDefault();
        canvas.focus({ preventScroll: true });
        try { canvas.setPointerCapture(e.pointerId); } catch {}
        const [x, y] = toSurfaceCoords(e);
        onPointer(1 | ((e.button & 3) << 2) | (packModifiers(e) << 4), x, y);
    };

    const handlePointerUp = (e) => {
        try {
            if (canvas.hasPointerCapture(e.pointerId)) {
                canvas.releasePointerCapture(e.pointerId);
            }
        } catch {}
        const [x, y] = toSurfaceCoords(e);
        onPointer(2 | ((e.button & 3) << 2) | (packModifiers(e) << 4), x, y);
    };

    const handleContextMenu = (e) => {
        e.preventDefault();
    };

    const handleWheel = (e) => {
        e.preventDefault();
        onWheel(e.deltaX, e.deltaY, (e.deltaMode & 3) | (packModifiers(e) << 4));
    };

    const handleKeyDown = (e) => {
        if (shouldPreventKeyDefault(e)) {
            e.preventDefault();
        }
        onKey(e.code || "", 1 | (packModifiers(e) << 4));
        if (isPrintableKey(e)) {
            onText(e.key);
        }
    };

    const handleKeyUp = (e) => {
        onKey(e.code || "", 0 | (packModifiers(e) << 4));
    };

    const handleCompositionEnd = (e) => {
        if (e.data) {
            onText(e.data);
        }
    };

    const handleResize = () => {
        syncSize(handle);
    };

    const handleUnload = () => {
        if (!state.detached) {
            onUnload();
        }
    };

    canvas.addEventListener("pointermove", handlePointerMove);
    canvas.addEventListener("pointerdown", handlePointerDown);
    canvas.addEventListener("pointerup", handlePointerUp);
    canvas.addEventListener("contextmenu", handleContextMenu);
    canvas.addEventListener("wheel", handleWheel, { passive: false });
    window.addEventListener("keydown", handleKeyDown);
    window.addEventListener("keyup", handleKeyUp);
    window.addEventListener("compositionend", handleCompositionEnd);
    window.addEventListener("resize", handleResize);
    window.addEventListener("pagehide", handleUnload);

    const resizeObserver = typeof ResizeObserver !== "undefined"
        ? new ResizeObserver(handleResize)
        : null;
    if (resizeObserver) {
        resizeObserver.observe(canvas);
    }

    state.cleanup.push(() => {
        canvas.removeEventListener("pointermove", handlePointerMove);
        canvas.removeEventListener("pointerdown", handlePointerDown);
        canvas.removeEventListener("pointerup", handlePointerUp);
        canvas.removeEventListener("contextmenu", handleContextMenu);
        canvas.removeEventListener("wheel", handleWheel);
        window.removeEventListener("keydown", handleKeyDown);
        window.removeEventListener("keyup", handleKeyUp);
        window.removeEventListener("compositionend", handleCompositionEnd);
        window.removeEventListener("resize", handleResize);
        window.removeEventListener("pagehide", handleUnload);
        if (resizeObserver) resizeObserver.disconnect();
    });

    instances.set(handle, state);
    return handle;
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

    for (const fn of state.cleanup) {
        fn();
    }
    state.cleanup.length = 0;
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
    if (!state || state.detached) return;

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

export function writeClipboard(text) {
    if (navigator.clipboard && navigator.clipboard.writeText) {
        navigator.clipboard.writeText(text).catch(() => {});
    }
}

export function nowMs() {
    return performance.now();
}
