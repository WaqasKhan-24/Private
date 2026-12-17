# Interpreter Audio (v0.1, personal-use test build)

Windows app: cleans your mic (noise cancellation, bass, clarity) and sets a different speaker for each app.

## 1. Get the .exe (no coding needed)
1. Make a free GitHub account, create a new **private** repository.
2. Upload every file from this folder (keep the `.github/workflows` folder).
3. Open the repo's **Actions** tab -> "build-exe" -> wait for the green tick -> download the **InterpreterAudio** artifact. Unzip: `InterpreterAudio.exe` is inside.
   (Alternative: install the .NET 8 SDK and run `dotnet run` in this folder.)

## 2. One-time setup
- Install a virtual cable (you already have VB-Cable). Restart the app after installing.
- Download **SoundVolumeView.exe** from nirsoft.net (SoundVolumeView page) and put it in the same folder as InterpreterAudio.exe. It does the per-app speaker switching.

## 3. Use
- In the app: choose your mic, choose **CABLE Input** as the output, press Start.
- In Martti / Zoom / Teams / etc: choose **CABLE Output** as the microphone.
- Speaker section: open the apps, play sound, press "Refresh app list", pick a speaker per app.

## Things to test first (I could not run this on Windows)
1. **Noise cancellation sounds wrong (quiet / robotic)?** In MicProcessor.cs change `RnnoiseScale` from `32768f` to `1f`.
2. **Build error on `_dn.Denoise(...)`?** The RNNoise.NET package version may use a slightly different method signature; send me the error text.
3. **Speaker switching does nothing?** Send me the message shown under the app list.
4. Check the delay by talking and listening to a recording from a test call.

## Before selling (important)
- VB-Cable: its license does not allow bundling/reselling. Use a redistributable virtual driver or have customers install their own.
- SoundVolumeView.exe: NirSoft freeware, not for redistribution inside a paid product without permission. It must be replaced by our own routing code.
- NAudio is MIT; RNNoise is BSD; check the RNNoise.NET package license.
- Get a code-signing certificate and add license keys.
