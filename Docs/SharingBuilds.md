# Sharing test builds

Friends get every build from **one Google Doc**, "SummonSupport Test Builds", in your Google Drive.
It lists every shared build, newest first, with a download link that anyone with the link can use.
Send friends the doc link once. After that, sharing a build is one menu click.

## Share a build (every time)

In Unity: **SummonSupport > Builds > Build And Share Test Build**

1. Builds the Windows player into `Builds/Multiplayer_TestBuilds/<yyyy-MM-dd_HH-mm>/`.
2. Opens a PowerShell window that:
   - zips the build into `Builds/Multiplayer_TestBuilds/_Shared/SummonSupport_<build>.zip` (the `*_DoNotShip` debug folders are left out),
   - uploads the zip to the Drive folder **SummonSupport Builds** and makes it "anyone with the link can view",
   - adds the build (date, branch, commit, link) to the Google Doc and prints the doc link,
   - copies a one-line summary of the build (date, branch, commit, link) to the clipboard, ready to paste in a chat.

Other menu items:
- **Share Latest Test Build**: shares the newest folder in `Multiplayer_TestBuilds` without building again (for a build made with File > Build).
- **Open Test Builds Folder**.

From a terminal, in the Unity project folder (`SummonSupport/`):

```powershell
.\Tools\BuildSharing\ShareBuild.ps1 -Note "new map generator"
```

Options: `-BuildFolder <path>` picks a build other than the newest. `-Note` adds text to the build's row in the doc. `-ZipOnly` only makes the zip.

The branch and commit in the doc are the ones checked out when you share the build, so share right after building.

## One-time setup (about 10 minutes)

1. Install rclone, the tool that uploads to Google Drive:

   ```powershell
   winget install Rclone.Rclone
   ```

   Open a new terminal afterwards so `rclone` is found.

2. Quick way: try rclone's built-in Google sign-in first. A browser tab opens: sign in and click **Allow**.

   ```powershell
   rclone config create summonsupport-gdrive drive scope=drive.file
   ```

   If that works, skip to step 4. If Google says "This app has reached its sign-in rate limit" (the built-in sign-in is
   shared by every rclone user in the world), try again a few hours later, or make your own Google sign-in, which is
   free and never blocked:
   In the browser, signed in with the Google account whose Drive should hold the builds:
   1. Open https://console.cloud.google.com/projectcreate, name the project `SummonSupport Builds`, click **Create**.
   2. Open https://console.cloud.google.com/apis/library/drive.googleapis.com (check that the new project is selected at the top) and click **Enable**.
   3. Open https://console.cloud.google.com/auth/overview, click **Get started**: app name `SummonSupport Builds`,
      your email as support email, audience **External**, your email as contact, accept and **Create**.
   4. Open https://console.cloud.google.com/auth/audience and click **Publish app**, then **Confirm**.
      Skip this and Google signs rclone out every 7 days. No Google review is needed, because rclone only asks for
      access to the files it creates itself.
   5. Open https://console.cloud.google.com/auth/clients, click **Create client**: type **Desktop app**, name `rclone`, **Create**.
      Keep the window with the **Client ID** and **Client secret** open.

3. Connect rclone to your Google Drive. Paste your own Client ID and secret in place of the two placeholders, then run:

   ```powershell
   rclone config create summonsupport-gdrive drive scope=drive.file client_id=PASTE_CLIENT_ID client_secret=PASTE_CLIENT_SECRET
   ```

   A browser tab opens. Sign in, click **Continue** on "Google hasn't verified this app" (it is your own app), then **Allow**.
   `drive.file` means rclone can only see the files it uploads itself. It cannot see the rest of your Drive.

4. Share your first build (menu item above). The PowerShell window prints the doc link. Send that link to your friends.

If rclone ever says the Google token expired or was revoked, run `rclone config reconnect summonsupport-gdrive:` and sign in again.

## For friends

The doc explains this too. Download the newest zip; Drive warns that it cannot scan large files for viruses, so click **Download anyway**. Extract the zip and run `SummonSupport.exe`. If Windows says "Windows protected your PC", click **More info**, then **Run anyway**.
Everyone in a session needs the same build.

## Good to know

- The doc is regenerated each time you share a build, so edits made in the doc are overwritten. The list of builds is kept in `Builds/Multiplayer_TestBuilds/_Shared/shared_builds.json`, with a backup copy in the Drive folder.
- Delete old zips in the **SummonSupport Builds** Drive folder when storage runs low. Their rows stay in the doc until you remove them from `shared_builds.json`.
- Smoke builds from the command line: `Unity.exe -batchmode -projectPath SummonSupport -executeMethod MultiplayerTestBuild.SmokeBuildAndExit` (this replaced `SmokeBuild.BuildAndExit`).
