# Google Play Store Upload & GitHub CI/CD Setup Guide

This guide explains how to publish **Open Tamil Keyboard** to the **Google Play Store** and configure direct automated updates from **GitHub Actions**.

---

## 1. Play Store Readiness Included in This Repo
- **Target & Compile SDK**: Updated to **API 36 (Android 16)** (`compileSdk = 36`, `targetSdk = 36`) using **AGP 8.9.1** & **Gradle 8.11.1** to satisfy Google Play's current target API requirements.
- **Release Optimization**: R8 shrinking/minification (`isMinifyEnabled = true`, `isShrinkResources = true`) with explicit keep rules in `android/app/proguard-rules.pro`.
- **Android App Bundle (`.aab`) Splits**: Configured with ABI & density splits enabled and `language.enableSplit = false` so Tamil & multilingual assets are never stripped.
- **Edge-to-Edge Window Insets**: `MainActivity.kt` handles Android 15/16 system bar insets cleanly.
- **Icons & Store Assets**: Generated `mdpi`–`xxxhdpi` launcher icons plus `store/playstore-icon-512.png` (`512x512`).
- **Privacy Policy**: Ready in `PRIVACY_POLICY.md` (zero network permissions, zero keystroke telemetry).

> **Important Check on `applicationId`**:
> The default `applicationId` in `android/app/build.gradle.kts` is `org.openkeyboard`. Google Play requires every published app to have a **globally unique** package ID. If Google Play Console says `org.openkeyboard` is already used by another developer, set a unique GitHub repository variable **`ANDROID_APPLICATION_ID`** (e.g., `com.kavintech.openkeyboard`) under **Settings → Secrets and variables → Actions → Variables** and update the default in `android/app/build.gradle.kts` to match before uploading your first `.aab`.

---

## 2. Generate Your Upload Keystore (One-Time Setup on Windows)

Run this in PowerShell inside `D:\Users\Siva\Desktop\open-keyboard\android` (keep the `.jks` file somewhere safe & backed up—**never commit it to Git**):

```powershell
& "D:\AndroidBuild\jdk\jdk-17.0.12+7\bin\keytool.exe" -genkeypair `
  -v -keystore release-keystore.jks `
  -alias openkeyboard `
  -keyalg RSA -keysize 2048 -validity 10000
```

Choose a strong **keystore password** and **key password** (you will put both in GitHub Secrets).

To copy the Base64-encoded keystore to your Windows clipboard for GitHub Secrets:

```powershell
[Convert]::ToBase64String([IO.File]::ReadAllBytes("D:\Users\Siva\Desktop\open-keyboard\android\release-keystore.jks")) | Set-Clipboard
```

*(Optional local `.aab` test build: copy `store/keystore.properties.example` to `android/keystore.properties`, fill in your local keystore path & passwords, and run `gradle bundleRelease`.)*

---

## 3. Create Google Play Console App & First Manual Upload

Google requires the **very first** `.aab` of a new app to be uploaded manually in Google Play Console before API/GitHub uploads are allowed for that package:

1. Build your first signed `.aab` locally (using `android/keystore.properties`):
   ```powershell
   $env:JAVA_HOME='D:\AndroidBuild\jdk\jdk-17.0.12+7'
   cd D:\Users\Siva\Desktop\open-keyboard\android
   gradle bundleRelease --no-daemon
   ```
   Output file: `android/app/build/outputs/bundle/release/app-release.aab`
2. Open **Google Play Console** → **Create app**:
   - App name: `Open Tamil Keyboard`
   - Default language: English (United States)
   - App type: **App**, Pricing: **Free**
3. Complete **App Content** checklists:
   - **Privacy Policy URL**: `https://github.com/fullstack-developer-dotnet-csharp-php/open-keyboard/blob/main/PRIVACY_POLICY.md` *(or GitHub Pages URL)*
   - **Data Safety**: Declare **No, we do not collect or share user data** (app uses zero internet permissions).
   - **Target Audience / Ads / Content Rating**: No ads, productivity/tools utility.
4. Complete **Main Store Listing**:
   - **App icon**: Upload `store/playstore-icon-512.png` (`512x512`)
   - **Feature graphic**: Upload a `1024x500` PNG banner
   - **Screenshots**: Upload at least 2 phone screenshots (and tablet screenshots if supporting tablets)
5. Go to **Testing → Internal testing → Create new release**, opt into **Play App Signing**, and upload your first `app-release.aab` (`versionCode` `2` or higher).

---

## 4. Connect GitHub Actions for Direct Play Store Updates

### Step A: Create a Google Cloud Service Account JSON
1. Open **Google Cloud Console** → select/create a project → **APIs & Services → Enable APIs & Services** → search and enable **Google Play Android Developer API**.
2. Go to **IAM & Admin → Service Accounts → Create Service Account** (e.g., `github-play-deploy`).
3. Open that service account → **Keys → Add Key → Create new key → JSON** and download the `.json` file.
4. Go back to **Google Play Console → Users and permissions → Invite new users**:
   - Paste the Service Account **email** (`...@...gserviceaccount.com`)
   - Grant **Release to testing tracks** + **Release apps to production** (under **App permissions** for `Open Tamil Keyboard`, or Account permissions) → **Invite user / Save**.

### Step B: Add 5 Secrets in GitHub
In your GitHub repository → **Settings → Secrets and variables → Actions → Repository secrets**, add:

| Secret Name | Value |
| :--- | :--- |
| `ANDROID_KEYSTORE_BASE64` | Base64 string of `release-keystore.jks` (from Step 2) |
| `ANDROID_KEYSTORE_PASSWORD` | Your keystore password |
| `ANDROID_KEY_ALIAS` | `openkeyboard` (or the alias you chose) |
| `ANDROID_KEY_PASSWORD` | Your key password |
| `GOOGLE_PLAY_SERVICE_ACCOUNT_JSON` | Full raw text content of the downloaded `.json` key |

*(Optional Repository Variable under **Variables** tab: `ANDROID_APPLICATION_ID` if you use a custom package ID other than `org.openkeyboard`.)*

---

## 5. Deploy Updates Directly from GitHub

Once Steps 2–4 are configured, every future Play Store update takes one click or one git tag:

* **Option 1 — Manual Click from GitHub UI**:
  Go to **GitHub → Actions → Deploy Android to Google Play Store → Run workflow**, choose track (`internal`, `alpha`, `beta`, or `production`), and click **Run workflow**.
* **Option 2 — Push a Version Tag (Auto-Deploys to Internal Track)**:
  ```powershell
  git tag v2.0.2
  git push origin v2.0.2
  ```

The workflow (`.github/workflows/play-store-deploy.yml`) automatically runs unit tests, builds & signs `app-release.aab` with an incrementing `versionCode`, archives the `.aab`, and pushes the release directly to Google Play Console.
