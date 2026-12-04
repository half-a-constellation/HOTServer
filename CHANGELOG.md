0.6.0

HOTServer now has a control panel! Get [HOTCtl](https://github.com/half-a-constellation/HOTCtl). It does everything hotcli does from one window. Scripts can still be used if you wish to manually run it.
The scripts are now included in the release zip along with the dll.
Setup now handled by the GUI
Display a banner when you run the game for the first time, without using the gui, showing that it is installed, with a link for the GUI.
(Experimental) support for weekly steam maintenance. Lobbies should be re-created with existing details when steam is back online  
The server now re-hosts itself if Steam drops the lobby  
Scheduled restarts are now more flexible, supporting specific days and times in a week. Controlled by the GUI now  
Smart restarts wait for the server to be empty before restarting, up to a max wait you choose  
Players get warned in chat 30, 15, 5 or 1 minutes before a scheduled restart  
Crash detection is now a setting. When it's on, hotwatch starts together with the server  
Added welcome messages for players who join  
Added a chat log, and sending messages as the server, to everyone or to one player privately  
Added kick, ban, unban, mute and unmute. Muted players' messages are hidden from everyone  
Added join requests (accept/deny) and player reports  
Added a player roster with ID cards, and optional player portraits  
Added headless mode as a setting, and showing/hiding the game window while it runs  
Name, visibility, request to join and tags now update on the running server  
Max players goes up to 128  
Renamed all instances of reboot to restart
Renamed most settings to match the config file. Run `hotcli help` for the full list  
Removed the legacy Enabled setting.
Added a migration handler for older configs. Those from 0.5.0 are migrated automatically, with a backup next to the original. Launch the game once after updating
Switched to AGPL