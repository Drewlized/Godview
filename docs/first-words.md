# What can I say?

Bring the program you want to use to the front. While GODVIEW is listening, say [“What can I say here?”](../src/Abilities.cs#L148). While the examples are still showing, ask [“What else?”](../src/Abilities.cs#L146) for another page.

**To interrupt GODVIEW, say [“Stop”](../src/StopRequest.cs#L21) on its own.** If GODVIEW asks a question, check the target and what will change before you agree.

Each link shows where GODVIEW recognizes those words. Examples marked *Auto* need automatic actions enabled to appear in help. *Check first* flags an action that could replace work or interrupt playback. The label is advice and doesn't switch on a confirmation dialog.

## Windows, from any program

- [“Open Notepad”](../src/Abilities.cs#L63) gives you a place to write.
- [“Set a timer for five minutes”](../src/Abilities.cs#L60) helps you keep track of a break.
- [“Show the desktop”](../src/Abilities.cs#L66) gets windows out of the way.
- [“Open Bluetooth settings”](../src/Abilities.cs#L67) takes you to the place to manage devices.

## File Explorer

Open a folder window first. For the second example, select some files.

- [“Open Downloads”](../src/Abilities.cs#L57)
- [“What do I have selected?”](../src/ExplorerRequest.cs#L210)
- [“Find the PDF I downloaded yesterday”](../src/Abilities.cs#L58)

## Excel for Windows

Open a workbook. Try these on a sheet with a value in A1 and a formula in B2.

- [“List the sheets”](../src/ExcelRequest.cs#L286)
- [“Read A1”](../src/ExcelRequest.cs#L290)
- [“What is the formula in B2?”](../src/ExcelRequest.cs#L279)

## Writing in Word, Notepad, WordPad, Notepad++, OneNote, LibreOffice, VS Code or Obsidian

[These programs share editing help.](../src/Abilities.cs#L166) Click inside an editable document first. Try each example separately. Clear any selection before typing or pasting unless you want to replace it.

- [“Select all”](../src/Abilities.cs#L51) highlights the contents.
- [“Save it”](../src/Abilities.cs#L53) saves your changes. *Check first.*
- [“Type hello, how are you?”](../src/Abilities.cs#L54) writes at the cursor. *Auto. Check first.*
- [“Paste it”](../src/Abilities.cs#L55) inserts what you copied. *Check first.*

## Chrome, Edge, Brave, Firefox, Vivaldi or Opera

[With a browser in front](../src/BrowserOps.cs#L9), try these on a long page.

- [“Scroll down”](../src/Abilities.cs#L39) moves down the page. *Auto.*
- [“Zoom in”](../src/Abilities.cs#L44) makes the page easier to read. *Auto.*
- [“Open a new tab”](../src/Abilities.cs#L40) gives you another page. *Auto.*
- [“Show numbers”](../src/Abilities.cs#L41) labels controls you can refer to.
- [“Make the browser full screen”](../src/Abilities.cs#L49) gives the page more room.

## YouTube in a browser

[Keep YouTube in the active tab.](../src/YouTube.cs#L102) All three can interrupt playback. *Auto. Check first.*

- While watching, say [“Pause the video”](../src/Abilities.cs#L36).
- With at least two results showing, say [“Play the second video”](../src/Abilities.cs#L35).
- When another video is available, say [“Next video”](../src/Abilities.cs#L37).

## OBS Studio

With [OBS Studio in front](../src/SkillApps.cs#L36) and [skills enabled](../src/FastDesk.cs#L51), try one of these requests. [Review the proposed action before continuing.](../src/SkillTurn.cs#L87)

- [“Open stats”](../src/skills/obs.json#L597) shows performance information.
- [“Open multiview”](../src/skills/obs.json#L784) lets you see several scenes together.
- [“Open the plugin manager”](../src/skills/obs.json#L879) shows installed plugins.
