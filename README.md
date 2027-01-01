# Typonom

A Windows desktop pet that eats your typos. It watches the text box you're typing in, underlines mistakes, and fixes them in place when you say so. The proofreading runs on Claude, through Claude Code on your own PC and your own Claude plan.

![The four pets in every mood](docs/pets.png)

## What you need

- 64-bit Windows 10 (version 1903 or later) or Windows 11
- A Claude plan that includes Claude Code, such as Pro or Max
- [Claude Code](https://claude.com/claude-code), installed and signed in

There is nothing else to install, and you don't need an API key.

## Set up

1. **Install Claude Code** from [claude.com/claude-code](https://claude.com/claude-code). Run `claude` in a terminal once and sign in.
2. **[Download Typonom-Setup.cmd](https://github.com/sampat1432002/typonom/releases/latest/download/Typonom-Setup.cmd)** and double-click it.
3. **Click Start watching** on the pet's welcome card. It reads nothing until you do.

Try it: click into Notepad, type `I has went to the store becuase it were open`, and wait a second or two.

**About the Windows warning.** The file isn't signed, so your browser or Windows may warn you. Choose **Keep** in the browser, then **More info** and **Run anyway**. The file is plain text, so you can open it in Notepad and read it first.

**What setup does.** It unpacks the source into `%LOCALAPPDATA%\Programs\Typonom`, builds it there with the C# compiler that comes with Windows, and adds a Start menu entry. It also makes Typonom start when you sign in, which you can turn off with **Start with Windows** in the pet's right-click menu. It doesn't need administrator rights.

**Update** by downloading and running the latest setup file. Your settings and dictionary stay.

**Uninstall** by running the setup file with `/uninstall` in PowerShell:

```powershell
& "$HOME\Downloads\Typonom-Setup.cmd" /uninstall
```

Your settings stay in `%APPDATA%\Typonom`. Delete that folder to remove them too.

## Use

- **Type anywhere.** Underlines appear a second or two after you pause: red for mistakes, blue for clarity, violet for tone.
- **Hover** an underlined word and click **Fix**, **Ignore** or **Add to dictionary**.
- **Press Ctrl+Alt+B** to fix everything in the box.
- **Click the pet** for the full list and to rewrite: Improve, Shorten, Friendlier, More formal, or your own instruction.
- **Right-click the pet** to choose another pet, pause, or stop watching an app.

The pet mirrors the tone of what you write, stays off your text, and says sorry if you catch up with it. Right-click it and open **Pet guide** to see every mood and how to bring it out, including how to make it angry. Rub the mouse over an upset pet to calm it down.

| Pet | |
| --- | --- |
| Blot | A drop of ink. Chews the wrong word. |
| Click | A cursor. Flies tip first and drags the word away. |
| Folio | A sheet of paper. Folds into a plane to travel, crumples up to sleep. |
| Comma | A cat. Its tail curls while it thinks and stands up when it finds something. |

![Cards and panels](docs/ui.png)

## Where it works

| Where | |
| --- | --- |
| Text boxes in Edge, Notepad and modern Windows apps | Yes, tested |
| Other browsers and apps with ordinary text boxes | Should work |
| Chat boxes in VS Code, Cursor and Windsurf | Built for Claude Code in VS Code; others may vary |
| Sublime Text | Plain text, Markdown and commit messages, with the add-on that setup offers |
| Code in an editor | Only text you select, with Ctrl+Alt+B |
| Google Docs | No, it draws its own text |
| Terminals and password managers | Never read |
| Apps running as administrator | No |

## Privacy

- When you click into a text box, its text goes to Claude under your own account, including text that was already there.
- Password fields, fields labelled like secrets, password managers and terminals are never read. The pet covers its eyes.
- Your text is never written to disk by Typonom. `%APPDATA%\Typonom` holds settings, your dictionary and an error log without any of your text in it.
- Typonom never sees your Claude password or tokens. It runs the `claude` program you installed and signed in to. It has no server, analytics or account of its own.
- The Sublime Text add-on answers only Typonom on your own PC, and only while Sublime Text is in front and Typonom isn't paused. It leaves out code files, code blocks and the changes Git lists in a commit message.
- To keep it out of an app or a website, click the pet while you're there and choose **Exclude**. Excluding a site also covers its subdomains, in Chrome, Edge, Firefox, Brave and other common browsers. If the pet offers only to exclude the app, it doesn't know that browser's sites, so exclude the browser instead. To undo it, right-click the pet and open **Excluded**. The list stays on your PC, in Typonom's settings.

## Usage limits

Checks count towards your Claude plan's limits, shared with everything else you do in Claude. Only paragraphs that changed are checked.

## If something goes wrong

| What you see | What to do |
| --- | --- |
| "I can't find Claude Code" | Install it from [claude.com/claude-code](https://claude.com/claude-code), then start Typonom again |
| "You're signed out of Claude" | Run `claude` in a terminal and sign in |
| "Claude Code is set up with an API key" | Run `claude` and sign in with your Claude account instead |
| The pet covers its eyes | It's paused, you're in a private field, or you excluded that app or site. Right-click it to choose **Resume watching** or open **Excluded** |
| Nothing happens in Sublime Text | Run setup again and say yes to the add-on. It works in `.txt` and `.md` files and in new tabs set to Plain Text or Markdown |
| No underlines in an app | Select the text and press Ctrl+Alt+B |
| VS Code asks about a screen reader | Choose **No**. Typonom reads text boxes the way screen readers do |
| Setup closes or says scripts are blocked | Your workplace may block PowerShell scripts. Ask your IT team |

Still stuck? [Open an issue](https://github.com/sampat1432002/typonom/issues). Leave out any private text.

## Build it yourself

```powershell
.\build.ps1        # compiles Typonom.exe and runs the self-checks
.\pack.ps1         # regenerates Typonom-Setup.cmd; run it after changing the source
.\test\run.ps1     # types into real windows for a few minutes; don't touch the PC meanwhile
```

`Typonom.exe --claude out.txt` checks the connection to Claude and prints timings.

## License

[MIT](LICENSE). Typonom is an independent project. It isn't made, endorsed or supported by Anthropic. Your use of Claude is covered by Anthropic's own terms.
