# Desktop demo

The browser build uses the same workbench and exercise checks as the VR scene. The camera, hands and controls are different. The export runs inside `Builds/DesktopProject`, so it never has to remove the XR rig from the original scene.

## Run the ZIP

For an HTML5 host like itch.io, upload `FirstResponse-itch.zip` intact. Keep `index.html` at the top level.

For a local run, unzip it, open a terminal in the folder with `index.html`, then run:

```sh
python3 -m http.server 8000 --bind 127.0.0.1
```

Open [localhost:8000](http://localhost:8000) in Chrome. Press Ctrl+C in the terminal to stop the server.

## Make a fresh build on macOS

Install Unity 6000.6.11f1 with Web Build Support, Python 3, Node.js and zip. From the project root:

```sh
python3 DesktopDemo/prepare.py
/Applications/Unity/Hub/Editor/6000.6.11f1/Unity.app/Contents/MacOS/Unity \
  -batchmode -quit -projectPath "$PWD/Builds/DesktopProject" \
  -buildTarget WebGL -executeMethod BuildDesktop.Export \
  -logFile "$PWD/Builds/web.log"
node DesktopDemo/package.cjs
unzip -t Builds/FirstResponse-itch.zip
```

Wait for Unity to finish successfully before packaging. Keep the generated desktop project closed during export. The script writes the new ZIP to `Builds/` and replaces the previous one there.

## Check a run

With Chrome and Playwright installed, serve `Builds/Web` on port 8742. In another terminal, run the test from the project root.

```sh
python3 -m http.server 8742 --bind 127.0.0.1 --directory Builds/Web
```

```sh
node DesktopDemo/test.cjs
```

The test uses normal keyboard and mouse input. It opens the controls, moves around the room, pauses, restarts, finishes the guided graze exercise and places the kit in timed mode. Screenshots go in `Builds/QA`. This checks the desktop build, not tracking or performance on a physical headset.
