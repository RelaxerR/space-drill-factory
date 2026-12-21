#!/usr/bin/env bash
set -euo pipefail
for key in IOS_CERTIFICATE_BASE64 IOS_CERTIFICATE_PASSWORD IOS_PROFILE_BASE64 APPLE_TEAM_ID APP_STORE_CONNECT_KEY_ID APP_STORE_CONNECT_ISSUER_ID APP_STORE_CONNECT_PRIVATE_KEY_BASE64; do
  if [[ -z "${!key}" ]]; then echo "::error::Missing $key"; exit 1; fi
done
umask 077
folder="$RUNNER_TEMP/space-drill-signing"
mkdir -p "$folder"
printf '%s' "$IOS_CERTIFICATE_BASE64" | base64 --decode > "$folder/distribution.p12"
printf '%s' "$IOS_PROFILE_BASE64" | base64 --decode > "$folder/profile.mobileprovision"
security cms -D -i "$folder/profile.mobileprovision" > "$folder/profile.plist"
profile_uuid=$(/usr/libexec/PlistBuddy -c 'Print UUID' "$folder/profile.plist")
profile_name=$(/usr/libexec/PlistBuddy -c 'Print Name' "$folder/profile.plist")
team=$(/usr/libexec/PlistBuddy -c 'Print TeamIdentifier:0' "$folder/profile.plist")
app_id=$(/usr/libexec/PlistBuddy -c 'Print Entitlements:application-identifier' "$folder/profile.plist")
[[ "$team" == "$APPLE_TEAM_ID" && "$app_id" == "$APPLE_TEAM_ID.com.relaxerrgames.spacedrillfactory" ]]
keychain="$folder/build.keychain-db"
keychain_password=$(openssl rand -hex 24)
security create-keychain -p "$keychain_password" "$keychain"
security set-keychain-settings -lut 21600 "$keychain"
security unlock-keychain -p "$keychain_password" "$keychain"
security import "$folder/distribution.p12" -P "$IOS_CERTIFICATE_PASSWORD" -A -t cert -f pkcs12 -k "$keychain"
security set-key-partition-list -S apple-tool:,apple: -s -k "$keychain_password" "$keychain"
security list-keychains -d user -s "$keychain"
mkdir -p "$HOME/Library/MobileDevice/Provisioning Profiles"
profile_path="$HOME/Library/MobileDevice/Provisioning Profiles/$profile_uuid.mobileprovision"
cp "$folder/profile.mobileprovision" "$profile_path"
{
  echo "IOS_KEYCHAIN=$keychain"
  echo "IOS_PROFILE_INSTALLED=$profile_path"
  echo "IOS_PROFILE_NAME=$profile_name"
} >> "$GITHUB_ENV"
