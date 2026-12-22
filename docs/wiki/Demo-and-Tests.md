# Demo and Tests

## Run the demo

The demo recreates a Windows 7-style desktop with [7.css](https://khang-nd.github.io/7.css/).

![GdomUi demo with the message log and system statistics](https://raw.githubusercontent.com/victorgodoka/dd-gdom/main/docs/demo.png)

1. Download `gDOM.zip` from the [latest release](https://github.com/victorgodoka/dd-gdom/releases/latest) and extract it. Open the folder in Godot and build the C# project.
2. Press **F5**. The demo is the main scene. If you copied `demo/` into your own project, open
   `addons/gdom_ui/demo/GdomUiDemo.tscn` and press **F6**.
3. Click the **Computer** icon to open the **System** window. The game sends the statistics in it once a second.
4. Click **Send ping** to send a request and read the reply in the message log.
5. Click **Go to the game** to hide the desktop and return to the game.
6. Click **Back to Windows 7** to show the desktop again.

If you can’t see the demo or click it, read [Troubleshooting](Troubleshooting.md).

## Router tests

The release zip doesn’t include the tests, so clone the repository to run them. The router files don’t use
Godot, so you only need the .NET SDK:

```sh
dotnet test addons/gdom_ui/tests
```

GitHub Actions runs these tests on each push to `main` and on each pull request.

## Web view self-test

To test the web view, run the demo scene with the self-test argument:

```sh
godot --path . addons/gdom_ui/demo/GdomUiDemo.tscn -- --gdom-selftest
```

The self-test logs each step with a `[demo]` prefix.

1. It exchanges messages with the page.
2. It navigates to the page with a different query string.
3. It reloads the page.
4. It navigates to a fragment on the same page.
5. It tries a blocked URL.
6. It hides the web view and shows it again.
7. It quits the game.

The self-test also requests a file that doesn’t exist and a path outside the content folder. The two
"not found" warnings in the output are expected.
