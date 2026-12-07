![HOTServer / HOTCtl](https://raw.githubusercontent.com/half-a-constellation/HOTServer/main/docs/images/logos/hotserver-hotctl.png)

![Linux](https://img.shields.io/badge/Linux-compatible-brightgreen?logo=linux&logoColor=white)
![Windows](https://img.shields.io/badge/Windows-compatible-brightgreen?logo=windows&logoColor=white)
![Release](https://img.shields.io/github/v/release/half-a-constellation/HOTServer)
![License](https://img.shields.io/github/license/half-a-constellation/HOTServer)

# **A server mod for On-Together: Virtual Co-Working.**

### Run a server 24/7 without having to babysit it.

![Screenshot: HOTCtl Overview screen](https://raw.githubusercontent.com/half-a-constellation/HOTServer/main/docs/images/screens/Overview.png)

Normally an On-Together server only exists while someone has the window open, running the game.  
HOTServer runs and manages the server for you, on your PC or a cloud server, with or without a GPU. The HOTCtl app lets you run it like a proper server: restarts, moderation, chat and stats, all from one window.

## What it can do

- **Run the server without playing.**  
  The game opens your room automatically with your server name, player limit, visibility, settings and tags.  
  The game can run headless; no window or GPU usage, so feel free to play another game while hosting ;\)  
  Or hide and show itself too!, if you're the type of occasionally text and check on the server.
- **Manage itself**  
  Server crashed or process hung? Steam weekly maintenance or downtime? Steam dropping your server? HOTServer will re-host your lobby with the same settings.
- **Advanced moderation**  
  Mute someone to prevent them from sending any messages,  
  Kick someone (not a ban) from the lobby, while still allowing them to rejoin,  
  Ban someone who already left your lobby, and much more, all within one screen.
- **Run in the cloud**  
  Thats right. HOTServer is VPS-compatible, allowing you to host your server 24/7 in a cloud server instead of a spare laptop lying around or your own desktop.
- **Smart scheduled restarts**  
  To keep memory buildup in check, pick the times and days your server restarts. Smart restarts wait until the server is empty, up to a max wait limit you set, so nobody gets kicked mid-session.  
  Give players get a heads-up in chat 30, 15, 5 or 1 minutes before your scheduled restart.
- **Send welcome messages**  
  Greet everyone who joins with your own message! Welcome new players, restate rules or promote your own discord server
- **Talk as the server and send private messages**  
  Send messages in the global chat as the server, or message one player privately, which only they will be able to see.
- **Manage join requests and reports**  
  Accept or deny join requests and read player reports, all from one screen.
- **Keep a track of what's happening**  
  A live log of the chat for you to keep up, see whos online, their ID card and their steam profile.
- **Advanced server analytics**  
  See how many people were online over upto 4 weeks, your busiest hours and your quietest one. HOTCtl reads and saves the stats when open, and automaically recommends off-peak hours for scheduled restarts.
- **Change settings live**  
  Server name, visibility, request to join and tags **can be changed on the fly without restarting the server!** Only a few settings like voice chat and player limit require a restart.
- **Allow you to play the game normally**  
  And in the chance you don't feel like hosting a server today, and want to join someone else, just launch the game normally from steam!
- **Mod Support**  
  Being a mod itself, it's compatible with other BepInEx mods (such as Heartbeat). If there is any problem, please open an Issue.
- **Be super lightweight.. and optimize the game**  
  The mod does not add overhead on top of the game. By enabling headless mode, you infact save 1.2 GiB VRAM, GPU usage and 1.2 GiB RAM on servers!

## Take a look

<table>
  <tr>
    <td align="center"><img src="https://raw.githubusercontent.com/half-a-constellation/HOTServer/main/docs/images/screens/Players.png" width="380" alt="Players"><br><b>Players</b></td>
    <td align="center"><img src="https://raw.githubusercontent.com/half-a-constellation/HOTServer/main/docs/images/screens/Moderation.png" width="380" alt="Moderation"><br><b>Moderation</b></td>
  </tr>
  <tr>
    <td align="center"><img src="https://raw.githubusercontent.com/half-a-constellation/HOTServer/main/docs/images/screens/Schedule.png" width="380" alt="Schedule"><br><b>Schedule</b></td>
    <td align="center"><img src="https://raw.githubusercontent.com/half-a-constellation/HOTServer/main/docs/images/screens/Activity.png" width="380" alt="Activity"><br><b>Activity</b></td>
  </tr>
  <tr>
    <td align="center"><img src="https://raw.githubusercontent.com/half-a-constellation/HOTServer/main/docs/images/screens/Console.png" width="380" alt="Console"><br><b>Console</b></td>
    <td align="center"><img src="https://raw.githubusercontent.com/half-a-constellation/HOTServer/main/docs/images/screens/Server.png" width="380" alt="Server"><br><b>Server</b></td>
  </tr>
  <tr>
    <td colspan="2" align="center"><img src="https://raw.githubusercontent.com/half-a-constellation/HOTServer/main/docs/images/screens/Settings.png" width="380" alt="Settings"><br><b>Settings</b></td>
  </tr>
</table>

## Install

1. Install BepInEx if not already installed (your mod manager, if any, should automatically install this).
2. Download and run [HOTCtl](https://github.com/half-a-constellation/HOTCtl/releases/latest) and follow the instructions. It automatically installs HOTServer into the game folder
3. Start the server using [HOTCtl](https://github.com/half-a-constellation/HOTCtl/releases/latest) and follow the instructions.

<!-- Detailed setup: [Windows](https://github.com/half-a-constellation/HOTServer/blob/main/docs/setup/windows.md) · [Linux](https://github.com/half-a-constellation/HOTServer/blob/main/docs/setup/linux.md) · [VPS](https://github.com/half-a-constellation/HOTServer/blob/main/docs/setup/vps.md) · [Mod manager](https://github.com/half-a-constellation/HOTServer/blob/main/docs/setup/mod-manager.md) -->

## Commands

Dont worry about commands ;\) HOTCtl manages all of this for you.  
You can run `hotcli` commands in the GUI itself, or if you'd rather use a terminal or a server without a screen, find the scripts in `BepInEx/plugins/HOTServer/scripts/` (`hotcli.ps1` on Windows).

Here a few commands you may want to know

```sh
hotcli start                    # start the server
hotcli status                   # display server status
hotcli set name My Server       # change the server name
hotcli restart                  # restart the server
hotcli help                     # lists every command with its explanation
```

use `hotcli help` or `help` (Terminal or GUI) for the full list

## Manual config editing

Settings live in `BepInEx/config/awe.hotserver.cfg` (or your manager's `BepInEx/config`). You can edit it manually when the server is not running

## Updating

After updating, launch the game once and and quit, before changing any settings.

## Help

[FAQ](https://github.com/half-a-constellation/HOTServer/blob/main/docs/FAQ.md) · [Report a bug](https://github.com/half-a-constellation/HOTServer/issues) · [Download HOTCtl](https://github.com/half-a-constellation/HOTCtl)

## Contributing

Contributions are welcome! Please feel free to submit a Pull Request.

This project was built with AI assistance. Features were designed, tested and reviewed by me. Future updates will be increasingly hand-written.

HOTServer started as a single plugin file with a few scripts and grew every release. It now runs as a dependency for HOTCtl.

## License

HOTServer is licensed under the AGPL-3.0 License - see the COPYRIGHT file for details.
