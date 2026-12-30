# Shadow Garden 99

**Shadow Garden Karaoke v35 · 999 Forever Edition**  
A karaoke and synchronized lyrics plugin for MusicBee on Windows, by Wade Stuurman.

## How a Juice WRLD fan ended up building a karaoke plugin

I’m Wade, a developer from South Africa. I’m a huge Juice WRLD fan, and I hate it when a game starts lagging while I’m trying to listen to music. That’s what got me into MusicBee. I wanted to put on my own collection, jump into a game and leave the music running in the background.

Then I wanted to get fancy.

I started thinking about the other half of listening to music, when the game is closed and the song has your full attention. What if you could walk up to a record player on your screen and click it to pause the track? What if picking an album changed the whole scene? What if you could go back and practise the one line you always miss without dragging the progress bar around?

Almost two years of work went into Shadow Garden. Version 35 is my **999 Forever Edition**, a personal tribute to the artist who got me started. The little detail I’d love you to try is switching between albums in the 3D shelf. You can go from a rainy highway to a sunset over water while the same song keeps playing.

## Give MusicBee a try

If you keep music on a Windows PC, [download MusicBee from its official site](https://getmusicbee.com/). Start with one folder of songs you love. Pick an album, check the cover art and tags, and make a playlist for your next gaming session. You can enjoy MusicBee on its own before adding anything here.

When you want to sing along, try Shadow Garden with a track that has timed lyrics. Find a line you always stumble over, loop it and listen to where the words land. If they light up too early or too late, adjust the timing and try again.

For gaming, I’d start with the lyrics panel and leave the 3D window closed. When you want the visuals, try Eco quality first. Reduced motion freezes environmental movement. Performance depends on your hardware and what else is running.



## Try it

With the plugin enabled, add the Shadow Garden panel in MusicBee, play a track with timed lyrics and click the panel. Press **Ctrl+Alt+I** for Control Center.

| Shortcut | What opens |
| --- | --- |
| Ctrl+Alt+F2 | Bedroom with an interactive turntable and album covers |
| Ctrl+Alt+F3 | Night Drive with playback-driven motion and rain |
| Ctrl+Alt+F4 | Album worlds. Press W to browse the shelf |
| Ctrl+Alt+9 | 999 Vault for a local collection |

The album scenes are designed around Juice WRLD albums. The repository includes no songs, recordings or album artwork. The WebView2 video companion for 3D views, FFmpeg, singing engine and language packs are separate from this source release.

## Build on Windows

Use .NET Framework 4.8 and a recent Roslyn C# compiler from Visual Studio Build Tools. From the repository root in PowerShell, run

    .\Source\Build.ps1
    .\Source\Test.ps1 -Only HostApiChecks,PhraseChecks,ChorusChecks

If your compiler is elsewhere, pass its full path to Build.ps1 with -CompilerPath and update the compiler path in Test.ps1. The output is Source\build\mb_ShadowGardenKaraoke.dll (x86). Close MusicBee including the tray icon, back up any existing plugin, copy the DLL to your MusicBee Plugins folder, then restart MusicBee and enable the plugin.

## Optional Vault folders

The public build looks in ShadowGarden\Music and ShadowGarden\Videos under your Windows user folder. To use different locations, set SG_MUSIC_ROOT and SG_VIDEOS_ROOT before starting MusicBee. The music root expects subfolders named “1. Released Discography”, “2. Unreleased Discography”, “3. Misc. Discography” and “4. Cover Art”.

## Contributing

For timing bugs, include your MusicBee version, the playback position, and what happened after a seek or track change. A short example with invented words and timestamps is enough. Keep personal media and logs out of pull requests.

## License

My code is available under the [MIT license](LICENSE). This is an independent fan project. Three.js and QRCoder retain their [Three.js](Source/THREE-LICENSE.txt) and [QRCoder](Source/QR-LICENSE.txt) license notices.

