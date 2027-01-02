#!/usr/bin/env bash
# Dev launcher for the ApexUI Gallery: desktop, web, Android and iOS. macOS, Linux and Windows Git Bash.
# Compatible with Bash 3.2+ (macOS default bash).

set -u

ROOT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"

SLN="ApexUI.sln"
SLN_MOBILE="ApexUI.Mobile.sln"
PROJ_DESKTOP="src/Gallery/Gallery.csproj"
PROJ_WEB="src/Gallery.Web/Gallery.Web.csproj"
PROJ_ANDROID="src/Gallery.Android/Gallery.Android.csproj"
PROJ_IOS="src/Gallery.iOS/Gallery.iOS.csproj"
PROJ_TESTS="tests/ApexUI.Tests/ApexUI.Tests.csproj"

APP_NAME="ApexUI Gallery"
APP_ID="com.apexui.gallery"
OUT_ROOT="$ROOT_DIR/publish"

CONFIG="Debug"
WASM_AOT=0
DEVICE=""
ASSUME_YES=0

case "$(uname -s)" in
    Darwin)               HOST_OS="macos" ;;
    MINGW*|MSYS*|CYGWIN*) HOST_OS="windows" ;;
    *)                    HOST_OS="linux" ;;
esac

case "$(uname -m)" in
    aarch64|arm64) HOST_ARCH="arm64" ;;
    *)             HOST_ARCH="x64" ;;
esac

# ANSI colors (disabled when output is not a TTY)
if [ -t 1 ]; then
    BOLD=$'\033[1m'
    DIM=$'\033[2m'
    REVERSE=$'\033[7m'
    RED=$'\033[31m'
    GREEN=$'\033[32m'
    YELLOW=$'\033[33m'
    BLUE=$'\033[34m'
    CYAN=$'\033[36m'
    RESET=$'\033[0m'
    HIDE_CURSOR=$'\033[?25l'
    SHOW_CURSOR=$'\033[?25h'
    CLEAR_LINE=$'\033[K'
else
    BOLD="" DIM="" REVERSE="" RED="" GREEN="" YELLOW="" BLUE="" CYAN="" RESET=""
    HIDE_CURSOR="" SHOW_CURSOR="" CLEAR_LINE=""
fi

restore_cursor() {
    [ -t 1 ] && printf '%s' "$SHOW_CURSOR"
}
trap restore_cursor EXIT

lower() {
    printf '%s' "$1" | tr -d '\r' | tr '[:upper:]' '[:lower:]'
}

trim() {
    local s="${1%$'\r'}"
    s="${s#"${s%%[![:space:]]*}"}"
    s="${s%"${s##*[![:space:]]}"}"
    printf '%s' "$s"
}

fail() {
    printf '%sError:%s %s\n' "$RED" "$RESET" "$1" >&2
    return 1
}

result() {
    printf '%s%s%s %s\n' "$GREEN$BOLD" "$1" "$RESET" "$2"
}

# Paths for Windows programs, which do not know /c/...
native_path() {
    if command -v cygpath >/dev/null 2>&1; then
        cygpath -m "$1"
    else
        printf '%s' "$1"
    fi
}

run_step() {
    local label="$1"
    shift

    printf '\n%s==> %s%s %s[%s]%s\n' "$CYAN$BOLD" "$label" "$RESET" "$DIM" "$CONFIG" "$RESET"
    printf '%s$ %s%s\n\n' "$DIM" "$*" "$RESET"

    local start_ts
    start_ts="$(date +%s)"

    # Allow Ctrl+C inside a child command without killing the interactive menu
    local interrupted=0
    trap 'interrupted=1' INT
    (cd "$ROOT_DIR" && "$@")
    local rc=$?
    trap - INT

    local elapsed=$(( $(date +%s) - start_ts ))

    printf '\n'
    if [ "$interrupted" -eq 1 ]; then
        printf '%s[Stopped]%s %s (%ss)\n' "$YELLOW$BOLD" "$RESET" "$label" "$elapsed"
        return 130
    elif [ "$rc" -eq 0 ]; then
        printf '%s[OK]%s %s (%ss)\n' "$GREEN$BOLD" "$RESET" "$label" "$elapsed"
    else
        printf '%s[FAILED]%s %s (exit %d, %ss)\n' "$RED$BOLD" "$RESET" "$label" "$rc" "$elapsed"
    fi
    return "$rc"
}

# Runs a command with CONFIG=Release and puts the chosen configuration back.
in_release() {
    local prev_config="$CONFIG"
    CONFIG="Release"
    "$@"
    local rc=$?
    CONFIG="$prev_config"
    return "$rc"
}

# ── Requirements ─────────────────────────────────────────────────────────────

check_dotnet() {
    if ! command -v dotnet >/dev/null 2>&1; then
        fail "dotnet SDK was not found in PATH."
        exit 1
    fi
}

check_workload() {
    local workload="$1" target="$2"
    if ! dotnet workload list 2>/dev/null | grep -qE "^${workload}[[:space:]]"; then
        fail "the .NET workload '$workload' is not installed."
        printf 'Install it with:\n  %s./dev.sh setup %s%s\n' "$CYAN$BOLD" "$target" "$RESET" >&2
        return 1
    fi
}

check_mac() {
    [ "$HOST_OS" = "macos" ] || fail "$1 needs a Mac with Xcode."
}

find_android_sdk() {
    local dir
    for dir in "${ANDROID_HOME:-}" "${ANDROID_SDK_ROOT:-}" \
               "${LOCALAPPDATA:-}/Android/Sdk" "$HOME/Library/Android/sdk" "$HOME/Android/Sdk"; do
        if [ -n "$dir" ] && [ -d "$dir" ]; then
            printf '%s' "$dir"
            return 0
        fi
    done
    return 1
}

default_android_sdk() {
    case "$HOST_OS" in
        windows) printf '%s' "${LOCALAPPDATA:-$HOME}/Android/Sdk" ;;
        macos)   printf '%s' "$HOME/Library/Android/sdk" ;;
        *)       printf '%s' "$HOME/Android/Sdk" ;;
    esac
}

# Fills ANDROID_PROPS. "setup android" puts a JDK beside the SDK. It goes before JAVA_HOME, which is often too old.
ANDROID_PROPS=()
android_props() {
    local sdk
    sdk="$(find_android_sdk)" || {
        fail "the Android SDK was not found."
        printf 'Install it with:\n  %s./dev.sh setup android%s\nor set ANDROID_HOME to an existing one.\n' "$CYAN$BOLD" "$RESET" >&2
        return 1
    }
    ANDROID_PROPS=("-p:AndroidSdkDirectory=$(native_path "$sdk")")
    local jdk
    jdk="$(dirname "$(native_path "$sdk")")/jdk"
    if [ -d "$jdk" ]; then
        ANDROID_PROPS+=("-p:JavaSdkDirectory=$jdk")
    fi
}

check_android() {
    check_workload android android && android_props
}

find_android_tool() {
    local sdk path
    sdk="$(find_android_sdk)" || sdk=""
    for path in "$sdk/$1" "$sdk/$1.exe"; do
        if [ -f "$path" ]; then
            printf '%s' "$path"
            return 0
        fi
    done
    command -v "$(basename "$1")"
}

first_android_device() {
    "$1" devices 2>/dev/null | tr -d '\r' | awk 'NR > 1 && $2 == "device" { print $1; exit }'
}

# Sets DEVICE to the one asked for, a connected one, or an emulator it starts.
pick_android_device() {
    [ -n "$DEVICE" ] && return 0
    local adb emulator avd
    adb="$(find_android_tool platform-tools/adb)" || { fail "adb was not found in the Android SDK."; return 1; }
    DEVICE="$(first_android_device "$adb")"
    [ -n "$DEVICE" ] && return 0

    emulator="$(find_android_tool emulator/emulator)" || emulator=""
    avd=""
    [ -n "$emulator" ] && avd="$("$emulator" -list-avds 2>/dev/null | tr -d '\r' | grep -v '^INFO' | head -n 1)"
    if [ -z "$avd" ]; then
        fail "no Android device. Connect a phone with USB debugging on, or create an emulator in Android Studio."
        return 1
    fi

    printf 'Starting the emulator %s%s%s...\n' "$BOLD" "$avd" "$RESET"
    "$emulator" -avd "$avd" >/dev/null 2>&1 &
    local waited=0
    while [ "$waited" -lt 180 ]; do
        DEVICE="$(first_android_device "$adb")"
        if [ -n "$DEVICE" ] && [ "$("$adb" -s "$DEVICE" shell getprop sys.boot_completed 2>/dev/null | tr -d '\r')" = "1" ]; then
            return 0
        fi
        sleep 3
        waited=$((waited + 3))
    done
    DEVICE=""
    fail "the emulator did not start within 3 minutes."
}

# ── Run ──────────────────────────────────────────────────────────────────────

cmd_run_desktop() {
    run_step "Launch Gallery" dotnet run --project "$PROJ_DESKTOP" -c "$CONFIG"
}

cmd_run_phone() {
    run_step "Launch Gallery (phone-sized window)" dotnet run --project "$PROJ_DESKTOP" -c "$CONFIG" -- --phone
}

cmd_run_web() {
    check_workload wasm-tools web || return $?
    run_step "Launch Gallery (Web)" dotnet run --project "$PROJ_WEB" -c "$CONFIG"
}

cmd_run_android() {
    check_android || return $?
    local asked="$DEVICE"
    pick_android_device || return $?
    run_step "Launch Gallery (Android, $DEVICE)" \
        dotnet build "$PROJ_ANDROID" -t:Run -c "$CONFIG" "${ANDROID_PROPS[@]}" "-p:AdbTarget=-s $DEVICE" --nologo -v minimal
    local rc=$?
    DEVICE="$asked"
    return "$rc"
}

cmd_run_ios() {
    check_mac "Running on iOS" || return $?
    check_workload ios ios || return $?
    if [ -n "$DEVICE" ]; then
        run_step "Launch Gallery (iOS, $DEVICE)" \
            dotnet build "$PROJ_IOS" -t:Run -c "$CONFIG" -p:RuntimeIdentifier=ios-arm64 "-p:_DeviceName=$DEVICE" --nologo -v minimal
    else
        run_step "Launch Gallery (iOS Simulator)" \
            dotnet build "$PROJ_IOS" -t:Run -c "$CONFIG" "-p:RuntimeIdentifier=iossimulator-$HOST_ARCH" --nologo -v minimal
    fi
}

cmd_run() {
    case "$(lower "${1:-}")" in
        ""|desktop|gallery) cmd_run_desktop ;;
        phone)              cmd_run_phone ;;
        web)                cmd_run_web ;;
        android)            cmd_run_android ;;
        ios)                cmd_run_ios ;;
        *) fail "unknown run target '$1' (expected: desktop, phone, web, android, ios)" ;;
    esac
}

# ── Build ────────────────────────────────────────────────────────────────────

build_project() {
    local label="$1" project="$2"
    shift 2
    run_step "$label" dotnet build "$project" -c "$CONFIG" "$@" --nologo -v minimal
}

cmd_build() {
    case "$(lower "${1:-}")" in
        ""|all)
            check_workload wasm-tools web || return $?
            build_project "Build Solution (desktop, web, tests)" "$SLN"
            ;;
        desktop|gallery)
            build_project "Build Gallery" "$PROJ_DESKTOP"
            ;;
        web)
            check_workload wasm-tools web || return $?
            build_project "Build Gallery (Web)" "$PROJ_WEB"
            ;;
        android)
            check_android || return $?
            build_project "Build Gallery (Android)" "$PROJ_ANDROID" "${ANDROID_PROPS[@]}"
            ;;
        ios)
            check_workload ios ios || return $?
            [ "$HOST_OS" = "macos" ] || printf '%sOnly compiled here: making an app needs a Mac.%s\n' "$YELLOW" "$RESET"
            build_project "Build Gallery (iOS)" "$PROJ_IOS"
            ;;
        mobile)
            check_android || return $?
            check_workload ios ios || return $?
            build_project "Build Mobile Solution (Android, iOS)" "$SLN_MOBILE" "${ANDROID_PROPS[@]}"
            ;;
        *)
            fail "unknown build target '$1' (expected: all, desktop, web, android, ios, mobile)"
            ;;
    esac
}

cmd_rebuild() {
    run_step "Clean Solution" dotnet clean "$SLN" -c "$CONFIG" --nologo -v q || return $?
    cmd_build all
}

# ── Package ──────────────────────────────────────────────────────────────────

create_zip() {
    local src_dir="$1"
    local zip_path="$2"

    if command -v ditto >/dev/null 2>&1; then
        ditto -c -k --sequesterRsrc --keepParent "$src_dir" "$zip_path"
    elif command -v powershell.exe >/dev/null 2>&1; then
        powershell.exe -NoProfile -Command "Compress-Archive -Path '$(native_path "$src_dir")' -DestinationPath '$(native_path "$zip_path")' -Force"
    elif command -v zip >/dev/null 2>&1; then
        (cd "$(dirname "$src_dir")" && zip -qr "$zip_path" "$(basename "$src_dir")")
    else
        fail "no zip tool found (expected ditto, powershell.exe, or zip)."
    fi
}

publish_desktop() {
    local rid="$1" out_dir="$2"
    run_step "Publish Gallery ($rid, self-contained)" \
        dotnet publish "$PROJ_DESKTOP" \
        -c Release \
        -r "$rid" \
        --self-contained true \
        -p:DebugType=None \
        -p:DebugSymbols=false \
        -o "$(native_path "$out_dir")" \
        --nologo -v minimal
}

# A folder with the executable and its zip: Windows and Linux.
package_folder() {
    local rid="$1"
    local app_dir="$OUT_ROOT/ApexUI-Gallery-${rid}"
    local zip_path="$app_dir.zip"

    rm -rf "$app_dir" "$zip_path"
    mkdir -p "$app_dir"

    publish_desktop "$rid" "$app_dir" || return $?
    run_step "Create shareable zip" create_zip "$app_dir" "$zip_path" || return $?

    printf '\n'
    result "App folder:   " "$app_dir"
    result "Shareable zip:" "$zip_path"
}

make_icns() {
    local icon_src="$1" icns_path="$2"
    command -v sips >/dev/null 2>&1 && command -v iconutil >/dev/null 2>&1 || return 0
    local iconset_dir size
    iconset_dir="$(mktemp -d)/Gallery.iconset"
    mkdir -p "$iconset_dir"
    for size in 16 32 128 256 512; do
        sips -z "$size" "$size" "$icon_src" --out "$iconset_dir/icon_${size}x${size}.png" >/dev/null
        sips -z "$((size * 2))" "$((size * 2))" "$icon_src" --out "$iconset_dir/icon_${size}x${size}@2x.png" >/dev/null
    done
    iconutil -c icns "$iconset_dir" -o "$icns_path"
    rm -rf "$(dirname "$iconset_dir")"
}

package_macos() {
    check_mac "Making a macOS .app" || return $?

    local rid="$1"
    local app_bundle="$OUT_ROOT/$APP_NAME.app"
    local macos_dir="$app_bundle/Contents/MacOS"
    local res_dir="$app_bundle/Contents/Resources"
    local zip_path="$OUT_ROOT/ApexUI-Gallery-${rid}.zip"

    rm -rf "$app_bundle" "$zip_path"
    mkdir -p "$macos_dir" "$res_dir"

    publish_desktop "$rid" "$macos_dir" || return $?
    chmod +x "$macos_dir/Gallery"
    make_icns "$ROOT_DIR/src/Gallery.iOS/Assets.xcassets/AppIcon.appiconset/AppIcon.png" "$res_dir/Gallery.icns"

    cat > "$app_bundle/Contents/Info.plist" <<PLIST
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
    <key>CFBundleName</key>
    <string>$APP_NAME</string>
    <key>CFBundleDisplayName</key>
    <string>$APP_NAME</string>
    <key>CFBundleIdentifier</key>
    <string>$APP_ID</string>
    <key>CFBundleVersion</key>
    <string>1.0.0</string>
    <key>CFBundleShortVersionString</key>
    <string>1.0.0</string>
    <key>CFBundlePackageType</key>
    <string>APPL</string>
    <key>CFBundleExecutable</key>
    <string>Gallery</string>
    <key>CFBundleIconFile</key>
    <string>Gallery</string>
    <key>LSMinimumSystemVersion</key>
    <string>12.0</string>
    <key>NSHighResolutionCapable</key>
    <true/>
</dict>
</plist>
PLIST

    run_step "Ad-hoc sign the app" codesign --force --deep --sign - "$app_bundle" || return $?
    run_step "Create shareable zip" create_zip "$app_bundle" "$zip_path" || return $?

    printf '\n'
    result "App bundle:   " "$app_bundle"
    result "Shareable zip:" "$zip_path"
}

package_web() {
    check_workload wasm-tools web || return $?

    local aot="$1"
    local staging_dir="$OUT_ROOT/ApexUI-Gallery-web-staging"
    local web_dir="$OUT_ROOT/ApexUI-Gallery-web"
    local zip_path="$web_dir.zip"

    rm -rf "$staging_dir" "$web_dir" "$zip_path"
    mkdir -p "$OUT_ROOT"

    local label="Publish Gallery (Web)" aot_prop="-p:RunAOTCompilation=false"
    if [ "$aot" = "1" ]; then
        label="Publish Gallery (Web + AOT)"
        aot_prop="-p:RunAOTCompilation=true"
    fi

    run_step "$label" \
        dotnet publish "$PROJ_WEB" -c Release "$aot_prop" -o "$(native_path "$staging_dir")" --nologo -v q
    local rc=$?
    if [ "$rc" -ne 0 ]; then
        rm -rf "$staging_dir"
        return "$rc"
    fi

    mv "$staging_dir/wwwroot" "$web_dir" || return $?
    rm -rf "$staging_dir"
    run_step "Create shareable zip" create_zip "$web_dir" "$zip_path" || return $?

    printf '\n'
    result "Static site:  " "$web_dir"
    result "Shareable zip:" "$zip_path"
}

package_android() {
    check_android || return $?

    local build_dir="$OUT_ROOT/android-staging"
    rm -rf "$build_dir" "$OUT_ROOT/ApexUI-Gallery.apk" "$OUT_ROOT/ApexUI-Gallery.aab"
    mkdir -p "$OUT_ROOT"

    run_step "Publish Gallery (Android)" \
        dotnet publish "$PROJ_ANDROID" -c Release "${ANDROID_PROPS[@]}" -o "$(native_path "$build_dir")" --nologo -v minimal
    local rc=$?
    if [ "$rc" -eq 0 ]; then
        cp "$build_dir/$APP_ID-Signed.apk" "$OUT_ROOT/ApexUI-Gallery.apk" &&
        cp "$build_dir/$APP_ID-Signed.aab" "$OUT_ROOT/ApexUI-Gallery.aab"
        rc=$?
    fi
    rm -rf "$build_dir"
    [ "$rc" -ne 0 ] && return "$rc"

    printf '\n'
    result "Installable:" "$OUT_ROOT/ApexUI-Gallery.apk"
    result "For Play:   " "$OUT_ROOT/ApexUI-Gallery.aab"
    printf '%sSigned with the debug key. Google Play needs your own: pass AndroidKeyStore, AndroidSigningKeyStore,\n' "$DIM"
    printf 'AndroidSigningKeyAlias, AndroidSigningKeyPass and AndroidSigningStorePass to dotnet publish.%s\n' "$RESET"
}

package_ios() {
    check_mac "Making an iOS .ipa" || return $?
    check_workload ios ios || return $?

    local build_dir="$OUT_ROOT/ios-staging"
    rm -rf "$build_dir" "$OUT_ROOT/ApexUI-Gallery.ipa"
    mkdir -p "$OUT_ROOT"

    # Needs a signing certificate and a provisioning profile for APP_ID in the keychain.
    run_step "Publish Gallery (iOS)" \
        dotnet publish "$PROJ_IOS" -c Release -r ios-arm64 -p:ArchiveOnBuild=true -o "$build_dir" --nologo -v minimal
    local rc=$?
    if [ "$rc" -eq 0 ]; then
        cp "$build_dir"/*.ipa "$OUT_ROOT/ApexUI-Gallery.ipa"
        rc=$?
    fi
    rm -rf "$build_dir"
    [ "$rc" -ne 0 ] && return "$rc"

    printf '\n'
    result "iOS app:" "$OUT_ROOT/ApexUI-Gallery.ipa"
}

cmd_package() {
    local target
    target="$(lower "${1:-$HOST_OS}")"
    case "$target" in
        windows|win)
            local arch="x64"
            [ "$HOST_OS" = "windows" ] && arch="$HOST_ARCH"
            in_release package_folder "win-$arch"
            ;;
        macos|mac|osx)
            in_release package_macos "osx-$HOST_ARCH"
            ;;
        linux)
            local arch="x64"
            [ "$HOST_OS" = "linux" ] && arch="$HOST_ARCH"
            in_release package_folder "linux-$arch"
            ;;
        win-x64|win-arm64|linux-x64|linux-arm64)
            in_release package_folder "$target"
            ;;
        osx-x64|osx-arm64)
            in_release package_macos "$target"
            ;;
        web)     in_release package_web "$WASM_AOT" ;;
        web-aot) in_release package_web 1 ;;
        android) in_release package_android ;;
        ios)     in_release package_ios ;;
        all)
            cmd_package windows && cmd_package web && cmd_package android || return $?
            if [ "$HOST_OS" = "macos" ]; then
                cmd_package macos && cmd_package ios
            fi
            ;;
        *)
            fail "unknown package target '$1' (expected: windows, macos, linux, web, web-aot, android, ios, all, or a runtime such as win-arm64)"
            ;;
    esac
}

# ── Test ─────────────────────────────────────────────────────────────────────

cmd_test() {
    local filter="${1:-}"
    if [ -n "$filter" ]; then
        run_step "Test ApexUI (filter: $filter)" dotnet test "$PROJ_TESTS" -c "$CONFIG" --nologo -v q --filter "$filter"
    else
        run_step "Test ApexUI" dotnet test "$PROJ_TESTS" -c "$CONFIG" --nologo -v q
    fi
}

# ── Setup ────────────────────────────────────────────────────────────────────

confirm() {
    [ "$ASSUME_YES" -eq 1 ] && return 0
    printf '%s [y/N] ' "$1"
    local answer=""
    read -r answer || return 1
    case "$(lower "$(trim "$answer")")" in
        y|yes) return 0 ;;
        *)     return 1 ;;
    esac
}

install_workload() {
    run_step "Install the .NET workload '$1'" dotnet workload install "$1" && return 0
    if [ "$HOST_OS" = "windows" ]; then
        printf '%sWhen .NET is installed in Program Files, run this from a terminal opened as administrator.%s\n' "$YELLOW" "$RESET"
    else
        printf '%sWhen .NET is installed for all users, run: sudo dotnet workload install %s%s\n' "$YELLOW" "$1" "$RESET"
    fi
    return 1
}

cmd_setup() {
    case "$(lower "${1:-}")" in
        web)
            install_workload wasm-tools
            ;;
        android)
            dotnet workload list 2>/dev/null | grep -qE "^android[[:space:]]" || install_workload android || return $?
            local sdk jdk
            sdk="$(native_path "$(find_android_sdk || default_android_sdk)")"
            jdk="$(dirname "$sdk")/jdk"
            printf '\nThis downloads the missing Android SDK packages to %s\nand a JDK to %s.\n' "$sdk" "$jdk"
            printf 'Their license: https://developer.android.com/studio/terms\n'
            confirm "Accept the license and install?" || { printf 'Nothing installed.\n'; return 1; }
            run_step "Install the Android SDK and JDK" \
                dotnet build "$PROJ_ANDROID" -t:InstallAndroidDependencies \
                "-p:AndroidSdkDirectory=$sdk" "-p:JavaSdkDirectory=$jdk" -p:AcceptAndroidSDKLicenses=True --nologo -v minimal
            ;;
        ios)
            install_workload ios || return $?
            [ "$HOST_OS" = "macos" ] || printf '%sHere iOS projects only compile. Running them needs a Mac with Xcode.%s\n' "$YELLOW" "$RESET"
            ;;
        *)
            fail "unknown setup target '${1:-}' (expected: web, android, ios)"
            ;;
    esac
}

print_help() {
    cat <<EOF
${BOLD}ApexUI Dev Launcher${RESET} (Windows Git Bash, macOS, Linux)

${BOLD}Usage:${RESET}
  ./dev.sh                                  Open interactive menu
  ./dev.sh [options] <command> [target]     Run a command directly

${BOLD}Commands:${RESET}
  run     [desktop|phone|web|android|ios]   Launch the Gallery (default: desktop)
                                            phone: desktop app in a phone-sized window
                                            android: connected device, or starts an emulator
                                            ios: Simulator, macOS only
  build   [all|desktop|web|android|ios|mobile]
                                            Build (default: all = ApexUI.sln, without mobile)
  rebuild                                   Clean and rebuild ApexUI.sln
  package [windows|macos|linux|web|web-aot|android|ios|all|<rid>]
                                            Release build in publish/ (default: this system)
  test    [-f <filter>]                     Run the tests
  setup   <web|android|ios>                 Install what building for the target needs
  help                                      Show this help

  A run target works on its own too: ./dev.sh android

${BOLD}Options:${RESET}
  -r, --release                             Release configuration (default: Debug)
  -d, --debug                               Debug configuration
  -s, --device <id>                         Android serial or iPhone name to run on
  -f, --filter <expr>                       Filter tests by expression
  -y, --yes                                 Accept the Android SDK license in setup
  --aot                                     AOT compilation for package web

${BOLD}Examples:${RESET}
  ./dev.sh phone
  ./dev.sh run android --release
  ./dev.sh package android
  ./dev.sh package web --aot
  ./dev.sh test -f Touch
EOF
}

# ── Menu ─────────────────────────────────────────────────────────────────────

# section | label | command
MENU=(
    "Run|Gallery|cmd_run_desktop"
    "|Gallery, phone-sized window|cmd_run_phone"
    "|Gallery (Web)|cmd_run_web"
    "|Gallery (Android)|cmd_run_android"
    "|Gallery (iOS Simulator)|cmd_run_ios"
    "Build|All (desktop, web, tests)|cmd_build all"
    "|Android|cmd_build android"
    "|iOS|cmd_build ios"
    "|Clean & Rebuild All|cmd_rebuild"
    "Package|Windows (.zip)|cmd_package windows"
    "|macOS (.app + .zip)|cmd_package macos"
    "|Web (static site + .zip)|cmd_package web"
    "|Android (.apk + .aab)|cmd_package android"
    "|iOS (.ipa)|cmd_package ios"
    "Tests|Run All Tests|cmd_test"
    "|Run Filtered Tests...|test_filtered"
    "Options|Set Up Android|cmd_setup android"
    "|Toggle Config (Debug <-> Release)|toggle_config"
    "|Quit|quit"
)

menu_field() {
    local rest="$1"
    case "$2" in
        section) printf '%s' "${rest%%|*}" ;;
        label)   rest="${rest#*|}"; printf '%s' "${rest%%|*}" ;;
        command) printf '%s' "${rest##*|}" ;;
    esac
}

pause_menu() {
    restore_cursor
    printf '\n%sPress Enter to return to menu...%s' "$DIM" "$RESET"
    read -r _
}

toggle_config() {
    if [ "$CONFIG" = "Debug" ]; then
        CONFIG="Release"
    else
        CONFIG="Debug"
    fi
}

test_filtered() {
    printf 'Filter expression (e.g. Touch): '
    local expr=""
    read -r expr || return 0
    cmd_test "$(trim "$expr")"
}

draw_menu() {
    local selected="$1"
    local full_clear="$2"

    if [ "$full_clear" -eq 1 ]; then
        printf '\033[2J\033[H'
    else
        printf '\033[H'
    fi

    local cfg_color="$GREEN"
    [ "$CONFIG" = "Release" ] && cfg_color="$YELLOW"

    printf '%s╔══════════════════════════════════════════════╗%s%s\n' "$CYAN" "$RESET" "$CLEAR_LINE"
    printf '%s║%s  %sApexUI Dev Launcher%s     Config: %s%-10s%s  %s║%s%s\n' \
        "$CYAN" "$RESET" "$BOLD" "$RESET" "$cfg_color$BOLD" "$CONFIG" "$RESET" "$CYAN" "$RESET" "$CLEAR_LINE"
    printf '%s╚══════════════════════════════════════════════╝%s%s\n' "$CYAN" "$RESET" "$CLEAR_LINE"

    local i=0
    while [ "$i" -lt "${#MENU[@]}" ]; do
        local section label
        section="$(menu_field "${MENU[$i]}" section)"
        label="$(menu_field "${MENU[$i]}" label)"
        [ -n "$section" ] && printf '  %s%s%s%s\n' "$BOLD$BLUE" "$section" "$RESET" "$CLEAR_LINE"
        if [ "$i" -eq "$selected" ]; then
            printf '  %s▸ %s %-36s %s%s\n' "$CYAN$BOLD" "$REVERSE" "$label" "$RESET" "$CLEAR_LINE"
        else
            printf '    %s%s\n' "$label" "$CLEAR_LINE"
        fi
        i=$((i + 1))
    done

    printf '  %s↑/↓ Move   Enter Run   c Toggle Config   q Quit%s%s\n' "$DIM" "$RESET" "$CLEAR_LINE"
}

read_key() {
    local key=""
    IFS= read -rsn1 key || return 1

    if [ "$key" = $'\x1b' ]; then
        local seq=""
        # Bash 4+ supports fractional timeouts; Bash 3.2 (macOS) requires integer seconds
        if [ "${BASH_VERSINFO[0]:-3}" -ge 4 ]; then
            IFS= read -rsn2 -t 0.05 seq || true
        else
            IFS= read -rsn2 -t 1 seq || true
        fi
        case "$seq" in
            "[A"|"OA") printf 'UP' ;;
            "[B"|"OB") printf 'DOWN' ;;
            "")        printf 'ESC' ;;
            *)         printf 'OTHER' ;;
        esac
    elif [ "$key" = "" ] || [ "$key" = $'\n' ] || [ "$key" = $'\r' ]; then
        printf 'ENTER'
    else
        printf '%s' "$key"
    fi
}

interactive_loop() {
    local selected=0
    local count="${#MENU[@]}"
    local needs_clear=1

    printf '%s' "$HIDE_CURSOR"
    while true; do
        draw_menu "$selected" "$needs_clear"
        needs_clear=0

        local key
        key="$(read_key)" || break

        case "$key" in
            UP|k|K)   selected=$(( (selected - 1 + count) % count )) ;;
            DOWN|j|J) selected=$(( (selected + 1) % count )) ;;
            c|C)      toggle_config ;;
            q|Q|ESC)  break ;;
            ENTER|" ")
                local action
                action="$(menu_field "${MENU[$selected]}" command)"
                case "$action" in
                    quit)          break ;;
                    toggle_config) toggle_config ;;
                    *)
                        restore_cursor
                        printf '\033[2J\033[H'
                        # Unquoted on purpose: a command and its target.
                        $action
                        pause_menu
                        needs_clear=1
                        printf '%s' "$HIDE_CURSOR"
                        ;;
                esac
                ;;
        esac
    done

    restore_cursor
    printf '\n'
}

main() {
    local cmd="" target="" filter=""
    while [ $# -gt 0 ]; do
        case "$1" in
            -r|--release)   CONFIG="Release" ;;
            -d|--debug)     CONFIG="Debug" ;;
            -y|--yes)       ASSUME_YES=1 ;;
            --aot)          WASM_AOT=1 ;;
            -h|--help|help) print_help; exit 0 ;;
            -f|--filter|-s|--device)
                if [ $# -lt 2 ]; then
                    fail "$1 requires an argument."
                    exit 1
                fi
                case "$1" in
                    -f|--filter) filter="$2" ;;
                    *)           DEVICE="$2" ;;
                esac
                shift
                ;;
            -*)
                fail "unknown option '$1'. See ./dev.sh help."
                exit 1
                ;;
            *)
                if [ -z "$cmd" ]; then
                    cmd="$(lower "$1")"
                elif [ -z "$target" ]; then
                    target="$1"
                else
                    fail "unexpected argument '$1'. See ./dev.sh help."
                    exit 1
                fi
                ;;
        esac
        shift
    done

    check_dotnet

    case "$cmd" in
        "")
            if [ -t 0 ] && [ -t 1 ]; then
                interactive_loop
            else
                print_help
            fi
            ;;
        run)                                   cmd_run "$target" ;;
        desktop|gallery|phone|web|android|ios) cmd_run "$cmd" ;;
        build)                                 cmd_build "$target" ;;
        rebuild)                               cmd_rebuild ;;
        package)                               cmd_package "$target" ;;
        test)                                  cmd_test "$filter" ;;
        setup)                                 cmd_setup "$target" ;;
        *)
            fail "unknown command '$cmd'. See ./dev.sh help."
            exit 1
            ;;
    esac
}

main "$@"
