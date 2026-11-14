#!/bin/bash

APP_NAME="Lightrealm"
APP_DIR="${APP_NAME}.app"
CONTENTS_DIR="${APP_DIR}/Contents"
MACOS_DIR="${CONTENTS_DIR}/MacOS"
RESOURCES_DIR="${CONTENTS_DIR}/Resources"

# Clean up any previous build
rm -rf "$APP_DIR"

# Create necessary directories
mkdir -p "$MACOS_DIR"
mkdir -p "$RESOURCES_DIR"

# Move built files to the .app structure
mv "bin/Release/net6.0/$APP_NAME" "$MACOS_DIR/"
mv "bin/Release/net6.0/Content" "$MACOS_DIR/"
mv bin/Release/net6.0/*.dll "$MACOS_DIR/"
mv bin/Release/net6.0/*.dylib "$MACOS_DIR/"
mv bin/Release/net6.0/*.json "$MACOS_DIR/"
mv bin/Release/net6.0/*.pdb "$MACOS_DIR/"
mv bin/Release/net6.0/*.ico "$RESOURCES_DIR/"

# Create Info.plist
cat <<EOL > "${CONTENTS_DIR}/Info.plist"
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
    <key>CFBundleDisplayName</key>
    <string>$APP_NAME</string>
    <key>CFBundleIdentifier</key>
    <string>com.yourcompany.$APP_NAME</string>
    <key>CFBundleVersion</key>
    <string>1.0</string>
    <key>CFBundleExecutable</key>
    <string>$APP_NAME</string>
    <key>CFBundlePackageType</key>
    <string>APPL</string>
    <key>LSMinimumSystemVersion</key>
    <string>10.9.0</string>
</dict>
</plist>
EOL

# Ensure the main executable has the correct permissions
chmod +x "$MACOS_DIR/$APP_NAME"

# Optional: Code signing (if you have an Apple Developer account)
# codesign --deep --force --verify --verbose --sign "Developer ID Application: Your Name (XXXXXXXXXX)" "$APP_DIR"
