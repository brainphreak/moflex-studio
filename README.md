# Moflex Studio

An all-in-one **SUPER MOFLEX** builder for **Windows, macOS and Linux** (the same app and features on all three). Give it a video file, a moflex or a SUPER MOFLEX. It produces a 3DS-ready moflex with track 1 audio, up to 7 more audio tracks, up to 3 other versions of the video (e.g. colour and black-and-white), up to 16 subtitle tracks, metadata and a poster. It updates itself from **Settings → Check for updates**.

Special thanks to lenn3 for discovering that raw AVI without audio prevents the moflex encoder hang at 99%, now things are super fast


![Moflex Studio converting a movie](docs/queue.png)

---

## Contents

- [Install](#install)
- [Updating](#updating)
- [Quick start](#quick-start)
- [What each tab does](#what-each-tab-does)
- [The queue](#the-queue)
- [How long it takes](#how-long-it-takes)
- [Where files go](#where-files-go)
- [Troubleshooting](#troubleshooting)
- [Command line](#command-line)
- [How it works](#how-it-works)
- [Folder layout](#folder-layout)
- [Building](#building)
- [Releasing an update](#releasing-an-update)

---

## Install

Download the one for your computer from the [Releases page](../../releases/latest). Nothing gets installed, and each one updates itself.

| System | Download | Then |
|---|---|---|
| **Windows** 10/11, 64-bit | `Moflex.Studio.zip` | Unzip it anywhere (Desktop, another drive, a USB stick) and run **`Moflex Studio.exe`**. SmartScreen may say "Windows protected your PC" because the app isn't code-signed: click **More info → Run anyway** (once). |
| **macOS** 12 or later, Apple Silicon | `Moflex.Studio-macos-arm64.zip` | Unzip it and move **Moflex Studio** to Applications. The app isn't notarized by Apple, so the first time **right-click it → Open → Open** (or System Settings → Privacy & Security → **Open Anyway**). |
| **macOS**, Intel | `Moflex.Studio-macos-x64.zip` | The same. |
| **Linux** x86-64 | `Moflex.Studio-x86_64.AppImage` | `chmod +x Moflex.Studio-x86_64.AppImage` and run it. It needs FUSE 2 (Ubuntu 24.04: `sudo apt install libfuse2t64`). |

**First launch:** it downloads what it needs on its own, with progress in the bottom status bar:
- **Python 3.11**: on Windows the embeddable one from python.org (about 11 MB); on macOS/Linux python-build-standalone (about 70 MB)
- **ffmpeg**: gyan.dev's build on Windows (about 110 MB), martin-riedl.de's on macOS/Linux

When the status bar says **Ready**, you're set. If a download fails, go to **Settings → Download missing tools** to retry. **Download missing tools** also gets the optional *open* moflex encoder.

**The Mobiclip encoder on macOS and Linux** is Nintendo's Windows program, so it runs under **Wine**. The output is byte-for-byte the same as on Windows.
- **macOS:** Studio downloads its own Wine (about 230 MB) the first time you encode with Mobiclip. On Apple Silicon, macOS may ask to install **Rosetta** for it: say yes.
- **Linux:** install your distribution's Wine first (Ubuntu: `sudo apt install wine`).
- Or choose the **open encoder** (Settings), which runs natively everywhere.

*(Optional)* Paste your own **TMDB token** into **Settings** and click **Save settings**. Without one, *Search TMDB* goes through clownsec.com.

Free disk space: the temporary lossless AVI is about **8–9 GB for a 90-minute movie**. It goes in your temp folder and is deleted automatically.

To remove Studio, delete it (and, on macOS/Linux, its data folder: see [Where files go](#where-files-go)).

---

## Updating

- At every start the app checks for a newer version. When there is one, the status bar says so.
- **Settings → Check for updates** (the button then reads **Update to 1.x**) downloads the new version, checks it, and restarts the app into it. It takes a few seconds.
- Your **settings, queue, Python and ffmpeg are kept**: the update only replaces the app's own files.
- It won't update while the queue is running. Finish or stop the queue first.
- Coming from 2.5 or older on Windows, the update button installs 2.6 like any update.
- **Coming from 1.2 or older** (no update button yet): download `Moflex.Studio.zip` from the [Releases page](../../releases) once and unzip it over the old folder. Close the app first. After that, updates come through the button.

---

## Quick start

**Fresh video → SUPER MOFLEX**

1. **Open...** a video file, or drag it onto the window. It reads the file and fills in sensible defaults: layout detected, English audio as track 1, every other audio stream as tracks 2, 3 and on, text subtitles, the title and year from the file name, and the minutes from its length.
2. Check the tabs (described below). Usually you only touch **Info + poster** (search TMDB, pick the result).
3. Click **Add to queue**. The editor clears so you can set up the next file.
4. Click **Start queue**.

**Edit an existing moflex or SUPER MOFLEX** (add, remove, reorder or relabel audio tracks and subtitles, add or rename video versions or choose which one is the main version, change the poster or info, fix quiet audio): open it the same way. The video is never re-encoded, so this takes seconds.

**A whole TV season:** set up and queue the first episode (search TMDB as **TV episode** and pick the show). Then drag the rest of the season onto the window: each episode gets the show's info and poster and its own episode title. See *Next episodes* under [Info + poster](#info--poster).

**Batch:** drag **several files or a whole folder** onto the window, or onto the `.exe` icon. Each one is queued with the current Video/Output settings and the defaults above.

---

## What each tab does

### Source line

Shows what was detected:
- **Video files:** resolution, frame rate, length, audio and subtitle counts, and the 3D layout.
- **Moflex files:** 2D/3D, the existing tracks and subtitles, and whether there's a poster.

### Video

![Video tab](docs/tab-video.png)

| Setting | Meaning |
|---|---|
| **Source layout** | **Auto** (detected), **2D**, **Half SBS** (each eye squeezed to half width), **Full SBS** (each eye full width), **Half over-under** (each eye squeezed to half height) or **Full over-under** (each eye full height). Over-under: the top picture is the left eye. Auto uses the shape of the picture and words in the file name ("SBS"; "OU", "HOU", "TAB", "over-under", "top and bottom"). Set it yourself if Auto guesses wrong. |
| **Output** | **3D** (two 400x240 eyes) or **2D** (one 400x240 picture). 2D output from a 3D source uses the left eye. For a moflex input, this only sets the 3D flag the player reads. |
| **Bitrate** | video bitrate in kbps. 1400 is the default (the official 3D setting). |
| **2D → 3D (iw3)** | makes a **2D** source 3D (see below). Pick a **template**; **Settings...** shows every setting. **Keep the 3D side-by-side video** saves iw3's full SBS file beside the output (it's deleted otherwise). |

The picture is always **letterboxed, never stretched**, so the aspect ratio is kept. Sources above 30 fps are halved (60 → 30).

#### 2D to 3D

With **2D → 3D (iw3)** ticked, a 2D film becomes a real 3D moflex. [iw3](https://github.com/nagadomi/nunif) (MIT) estimates the depth of every frame of the **full-size** picture with an AI depth model on your graphics card and draws the two eyes. The result is then encoded like any full side-by-side source. Audio and subtitles still come from the original file.

| Template | Model | For |
|---|---|---|
| **Best quality (top graphics card)** | Distill-Any-Depth Large | the default; the settings tuned by hand for the 3DS |
| **High quality** | Distill-Any-Depth Base | |
| **Medium quality** | Distill-Any-Depth Small | |
| **Low quality (low-end graphics card)** | Distill-Any-Depth Small, lighter depth and warp | |

- **Settings...** shows every iw3 setting (model, 3D strength, convergence, method, edge fix, flicker reduction...). **Use for this video** changes them for this video only; **Save as template...** keeps them as a template of your own (in `app\iw3_templates.json`), listed with the others. Any model iw3 knows can be typed in, e.g. `VDA_L` (Video Depth Anything).
- **Every converted file says how it was made**: its info gets a line like `conv3d=iw3 best: Distill_Any_L d1.7 c0.65 sod_v1 mlbw_l2s r512 e3/1 ema0.99`. A template you changed shows as `best (changed)`, so a file made with a smaller model is always told apart.
- **Install iw3...** appears when Studio can't find iw3. It installs iw3 into Studio's own folder (`iw3`, see [Where files go](#where-files-go)): a private Python, PyTorch with graphics-card support (NVIDIA on Windows/Linux, the Apple GPU on a Mac) and the models, **several GB**. An existing install in `Documents\iw3` is found by itself; one elsewhere can be set in **Settings...** (iw3 folder).
- **It's slow**: an RTX 4090 does about 0.6x real time with Best (a 1-minute 1080p clip took 2:34 in all; 1:20 with Low), so a 2-hour film takes roughly 3 hours. An NVIDIA card is strongly recommended.

**Versions of the film** (up to 4 in all, e.g. a colour and a black-and-white master):
- The list starts with **this file's video**. **Row 1 is the main version** (marked *main*): the file's normal video, what every player shows, including the official viewer. The other rows are for the CLOWNSEC player, which switches between them with **VIDEO > Version**.
- **Add file...** a video file (it's encoded exactly like the main one: same 2D/3D output and bitrate) or a moflex (used as it is; it must be the same size and 2D/3D mode). **Layout** is that file's own picture layout, like *Source layout* above.
- **Name** each one, this file's video too, in up to 7 characters (`B&W`, `COLOR`, `IMAX`): select a row, type it and click **Update selected**. That's what the player's Version row shows.
- **Default audio:** each version has the audio track the player switches to with it (the **Audio** column; set it with **Default audio** and **Update selected**). Every version starts at Track 1, so with a single audio track nothing changes. The viewer can still pick any track after switching. It follows its track when you reorder the Audio list, and falls back to Track 1 if that track is removed.
- **A version brings its own audio and subtitles.** When you add a video file, its audio and text subtitle streams appear in the Audio and Subtitles add boxes (labelled *Version N*), and the ones in a language the film doesn't have yet go straight into the lists. They're ordinary tracks that work with every version. Removing the version removes them again.
- **Up / Down** reorder the list. Move a version to row 1 to make it the main one. On a SUPER MOFLEX that only swaps the videos around, without re-encoding. **Remove** drops a version (this file's own video can't be removed).
- All versions must share one timeline: the player switches at the same moment. Each carries the same track 1 audio, so every audio track works with every version.
- Each version adds roughly the main video's size again.

### Audio

| Video file input | Moflex / SUPER MOFLEX input |
|---|---|
| ![Audio tab, video](docs/tab-audio-video.png) | ![Audio tab, moflex](docs/tab-audio-moflex.png) |

- **Track 1** is the in-band audio that plays in **any** moflex player.
  - **Video input:** pick a source stream, **Other file...** (any video or audio file), or **Silent**.
  - **Moflex input:** **Keep as it is**, **Keep, but fix the loudness** (for quiet files), or **Other file...**.
- **Tracks 2–8** are stored in the SUPER MOFLEX trailer. Only the CLOWNSEC player uses them; you switch in its SOUND menu.
  - The list shows them in order. Every other audio stream in a video file is added automatically; a SUPER MOFLEX keeps the tracks it has.
  - To add one, choose it in the box under the list (a track the file already has, a source stream, or **Other file...**), set its **Label** and click **Add track**. Select a row to change it, then **Update selected**. **Up/Down/Remove** manage the list.
  - **Label** is what the player shows (e.g. `JPN`, `COM` for commentary, `DUB`): 2–3 letters.
  - Each track adds about 160 MB per hour.
- **Offset** shifts an audio file that doesn't line up with the video, in seconds. Negative means the audio starts earlier.
- Every new track is **loudness-normalized** (EBU R128, -16 LUFS), so tracks sound equally loud.

### Subtitles

![Subtitles tab](docs/tab-subtitles.png)

- The list is what goes into the file, **in order. The first track is the default.** Maximum **16** tracks, each under 1 MB.
- **Add from:**
  - an embedded **text** stream in the source
  - a track the SUPER MOFLEX already has
  - a **.srt / .ass / .ssa file**
  - a text stream from **another video file**
- **Label** is what the player shows (`ENG`, `SPA`, `SDH`, `FRC` for forced and so on). **Offset** shifts the timing in seconds.
- Select a row, change the label or offset, and click **Update selected**. Use **Up/Down** to reorder.
- For video input, subtitle files next to the source with the same base name (`Movie.eng.srt`, `Movie.spa.srt`) are added automatically.
- **Image subtitles (PGS/VobSub) can't be used directly.** OCR them to `.srt` first, then add the file.

### Info + poster

![Info tab](docs/tab-info.png)

- **TMDB search:**
  1. Choose the type (**Movie**, **TV episode**, **Anime episode**, **Anime film**...), check the search text (pre-filled from the title), and click **Search TMDB**.
  2. Pick a result from the dropdown. Title, year, genres, runtime, date and description are filled in.
- **TV episodes:**
  1. Set **S** (season) and **E** (episode) next to the search *before* picking the show, so the episode title and description are fetched too.
  2. Picking the show fills in the episode's own **S**, **E** and title on the **Episode** row, like the title: that's what is saved in the file and used in its name, and you can change it there.
  3. Both are filled in automatically when the file name contains `S01E05` or `1x05`.
  4. The file name always uses the two-digit form: `S01e05`, never `S1e5`, so episodes sort in the right order everywhere.
- **Next episodes:** after you queue a TV episode, a box appears at the bottom of this tab: *Next episodes: use the info and poster of ...*. While it's ticked, every episode you open or drop next gets the same show title, year, genres, category, format and poster. Season and episode come from each file's name, or count up from the last one. If you picked the show from TMDB, each episode's title and description are fetched automatically. That makes a whole season one drag and drop. Untick it to stop. A movie file is never touched by it.
- **Minutes** is filled in from the length of the file. TMDB's number is only used when the length can't be read.
- **Type** (Movie, TV episode, Anime episode, Anime film, Short, Music video) is what the video *is*. **Category** is the shelf it sits on in the CLOWNSEC player. The shelf follows the type (TV episode → TV Shows, Anime episode or Anime film → Anime) unless you pick one of its own, such as **Concerts**; then it stays put. Both are saved in the file. (Anime episode is saved as an episode on the Anime shelf, Anime film as a movie on it.)
- **Genres:** type them, or click **Genres...** to tick them from a list (TMDB's movie and TV genres, and Anime). Genres you typed that aren't in the list are kept.
- **Specials:** season **0** holds a show's specials (`S00e03`), and episode **0** is a season's special (`S04e00`). Both are saved and shown as episodes of the show.
- **Everything is stored inside the file:** type, show title, season, episode and episode title along with the rest, so the CLOWNSEC player and Big Top know what a file is even after it's renamed. The file name is only a fallback, for files made before Studio 1.7: open one and add it to the queue to store its info (seconds, no re-encode).
- **Format:** `converted` for 2D→3D conversions and `native` for real 3D.
- **Poster:**
  - **Image...** uses your own picture (PNG, JPEG or WebP). Use this for your "in 3D" artwork.
  - **None** removes it.
  - **Keep original** keeps the one the file already has.
  - A TMDB pick fills in the TMDB poster when there isn't one already.
  - It's stored at 132x188, **stretched, not cropped**.
- **Leave the title empty** to keep the file's current info unchanged.

### Output

![Output tab](docs/tab-output.png)

- **Folder:** empty means next to the source file.
- **File name:** empty means automatic. The automatic name is shown underneath and follows the catalog convention:
  - Movies: `Title (YEAR) (3D) (S).moflex`
  - TV: `Show (YEAR) (3D) (S) - S01e05 - Episode Title.moflex`
- **SUPER MOFLEX:** untick it for a plain moflex (track 1 only, no trailer).
- **Over 4 GB:** a 3DS SD card is FAT32, which can't hold a file of 4 GB or more. Studio refuses such a job when you add it (and checks again before writing). Lower the bitrate, or drop audio tracks or versions.
- **Replace the original file:** when editing a moflex in place. Otherwise, if the name would be the same, it's saved as `... (edited).moflex`.

- **Also save the poster beside the moflex:** saves a `.jpg` copy of the poster with the same name. Studio remembers whether it was ticked.

### CIA

Builds an installable **CIA** from the finished moflex, so the film shows up on the HOME Menu with its own icon and banner (install it with FBI). Everything Studio needs for it downloads the first time you build a CIA: [makerom](https://github.com/3DSGuy/Project_CTR), the CLOWNSEC Player kit, and [VidInjector9002-CLI](https://github.com/FoofooTheGuy/VidInjector9000) by FoofooTheGuy (its banner frame; on Apple Silicon Macs it runs under Rosetta).

- **Player:**
  - **CLOWNSEC Player (recommended, the default):** a single-title CLOWNSEC Player that opens on the CIA's film list. Everything in a SUPER MOFLEX works: subtitles, audio tracks, versions, resume and the film's info.
  - **Nintendo video player:** the 3DS's own video app. It plays the video with its main audio track only (it stops about 2 seconds before the end of a file with SUPER MOFLEX extras, so those are left out of its copy).
- **Also build a CIA when the moflex is done:** off by default. The `.cia` is saved next to the moflex, with the same name.
- **CIA only:** for a moflex that is already finished. Studio doesn't make a new moflex; it just packs the one you opened. The `.cia` goes next to it, or into the Output tab's folder if one is set.
- **HOME name / HOME long name / Publisher:** the app's names on the HOME Menu (under the icon, and in the top screen's info). They're filled in for you from *Info + poster* (the title, and the title and year; an episode: `S01E02` and its title), or the file's own info. Change them as you like; the long name can be blank.
- **Icon and banner:** the previews show exactly what goes into the CIA. **Auto** draws them for you: the poster and title when there is a poster, or a coloured tile with the title (and its initials on the icon) when there isn't. **Image...** uses your own picture (PNG, JPEG or WebP) instead, cropped to fill (icon 48x48, banner 200x120). The banner gets the film-reel border.
- **Several films in one CIA...:** one CIA with up to 27 films or episodes. Add the moflex files and put them in order. Select one to change its **title** in the menu and its **picture** (**Image...**, or **Auto**: its poster, or a drawn one when it has none). Your files aren't changed: the edits go into the CIA's copy. The films must come to under 4 GB in all (the SD card is FAT32). It's added to the queue like any job.
- **Title ID:** worked out from the names, so building the same film again installs over the old CIA instead of beside it.

### Settings

![Settings tab](docs/tab-settings.png)

- **TMDB token:** the *API Read Access Token* from <https://www.themoviedb.org/settings/api>. It's stored only in Studio's `settings.json` (see [Where files go](#where-files-go)) and never committed.
- **Bitrate / Output folder:** defaults for new jobs.
- **Remember the last output folder:** when ticked (the default), new jobs start in the folder you last used, even after closing and reopening the app. Untick it to always start at the *Output folder* above.
- **Tools:** shows whether Python, ffmpeg, RunAsDate and the license were found. **Download missing tools** fetches Python and ffmpeg again.
- **Check for updates** / **Update to 1.x** and the version you're running: see [Updating](#updating).

---

## The queue

| Button | What it does |
|---|---|
| **Add to queue** | Adds the editor's settings as a job, then clears the editor. |
| **Edit** (or double-click) | Loads a job back into the editor. The button becomes **Update item**; **Cancel edit** discards your changes. The running job can't be edited. |
| **Remove / Up / Down** | Manage pending jobs. The Delete key also removes. |
| **Clear finished** | Removes the jobs that are done. |
| **Start queue** | Runs every Pending job, top to bottom. Jobs marked Error, Stopped or Interrupted are retried. |
| **Pause / Resume** | Freezes the running job, including the encoder, exactly where it is. Resume continues from there with nothing lost. |
| **Stop** | Ends the running job and deletes its temporary files. Its status becomes **Stopped**, and Start runs it again from the beginning. |

- Double-click a **Done** job to open its folder in Explorer. Hover over a job to see its source, output, and any error.
- **The queue is saved all the time** (`queue.json`). If the app, the computer or the power dies mid-job, reopen the app: the interrupted job is back to Pending and the finished ones stay done. Click Start to carry on.
- **A crash never leaves anything running.** ffmpeg and the encoder are tied to the app and end with it. Leftover temporary files are deleted the next time the app starts.
- **Status colors:** green is done, red is an error (hover for the reason), orange is stopped, interrupted or paused.
- **Length check:** if the source's audio runs longer than its video (an interrupted 2D-to-3D conversion, for example), the extra audio is cut so it ends with the picture, and the job finishes as **Done - check log** with a warning saying how much was cut. A warning also appears when the video itself comes out more than 2 seconds shorter than the source says.
- **The window can be resized, maximized and snapped** to half the screen. The editor keeps its size; the queue, its buttons and the log grow with the window.

### Progress stages

For a video file:

| Stage | What happens | Progress shown |
|---|---|---|
| **1/3 AVI** | Decodes the source and writes a lossless 400x240 / 800x240 AVI | real %, time left, speed |
| **2/3 Encoding** |  2 passes | estimate (the encoder reports nothing until it's done) |
| **3/3 Building** | Audio normalize and convert, subtitles, poster, info, trailer | per step |

Each other version made from a video file adds its own **AVI** and **Encoding** stages before Building, so a film with a B&W version shows 1/5 to 5/5. A moflex input only goes through **Building** (plus those stages if you add a version from a video file). With **Also build a CIA** ticked, a last **CIA** stage packs the finished moflex (a few seconds to a minute).

During the encode, the moflex encoder starts hidden in the system tray. Click its tray icon to watch it if you like. Don't close it, because that ends the encode.

---

## How long it takes

Measured on the server (32 threads), for a 76-minute 1080p HEVC full-SBS movie with two audio tracks:

| Stage | Time |
|---|---|
| Lossless AVI | ~5½ min |
| Moflex encode (3D, 1400 kbps, 2 passes) | ~4½ min |
| Building (two 76-min tracks normalized and converted, poster, info) | ~7 min |
| **Total** | **~17 min** |

Editing an existing moflex takes a few seconds. Each new audio track takes about a minute per hour of audio. Each other version made from a video file costs about as long again as the main AVI and encode.

---

## Where files go

- **The finished moflex:** the Output folder, or next to the source. It's written under a temporary name and renamed only when complete, so a half-written file never shows up there.
- **Temporary work:** the temp folder (`%TEMP%` on Windows), `moflex_studio_*`, holding the lossless AVI (several GB for a movie). It's deleted when the job finishes or is stopped, or at the next app start after a crash.
- **Settings, queue, downloaded tools, logs:**
  - Windows: in the app's own `app\` folder (`settings.json`, `queue.json`, `error.log`, `python\`, `bin\`).
  - macOS: `~/Library/Application Support/Moflex Studio/`.
  - Linux: `~/.local/share/moflex-studio/` (or `$XDG_DATA_HOME/moflex-studio`).
  - **Settings → Open app folder** opens it.
- **Updates:** downloaded into `app\update\`, which is removed once the new version is in place.

---

## Troubleshooting

| Problem | Fix |
|---|---|
| "Python / ffmpeg missing" | **Settings → Download missing tools**. You need internet access the first time. |
| "the moflex encoder is already open" | Close the Moflex Encoder GUI (or a stuck in Task Manager). Only one encoder can run at a time. |
| "3D output needs a 3D source" | The file looks 2D. Set **Video → Source layout** to a side-by-side or over-under layout, or choose 2D output. |
| macOS: "Moflex Studio can't be opened" / "is damaged" | Right-click → **Open**, or System Settings → Privacy & Security → **Open Anyway**. If it still says damaged: `xattr -dr com.apple.quarantine "/Applications/Moflex Studio.app"`. |
| Linux: the AppImage won't start ("FUSE") | Install FUSE 2 (`sudo apt install libfuse2t64` on Ubuntu 24.04), or run it with `--appimage-extract-and-run`. |
| Linux: "the Mobiclip encoder needs Wine" | `sudo apt install wine` (or your distribution's equivalent), or choose the open encoder in Settings. |
| A subtitle stream shows "(image: needs OCR)" | It's PGS/VobSub. Convert it to `.srt` with an OCR tool and add the file instead. |
| "subtitle N is ... bytes, over 1 MiB" | Split or clean the subtitle file. The player won't load a track over 1 MB. |
| Search TMDB finds the wrong film | Search by its IMDb id (`tt0109040`, or paste the imdb.com link). |
| Something odd happened | Check `error.log` (in the app folder: **Settings → Open app folder**). The app logs unexpected errors there instead of closing, and the log box under the queue shows the details of each job. |
| SmartScreen blocks the exe | **More info → Run anyway**. Or right-click the zip → Properties → **Unblock** before unzipping. |
| "The output would be about N GB, over the 4 GB..." | A 3DS SD card is FAT32 and can't hold a 4 GB file. Lower the bitrate, or drop audio tracks or video versions. |
| "video version N is WxH but the main one is ..." | Every version must be encoded the same way. Use a video file (Studio encodes it to match) or a moflex made with the same 2D/3D output. |
| "Update failed: ..." | Check the internet connection and try **Settings → Check for updates** again. A damaged download is detected and never installed. |

---

## Command line

```
"Moflex Studio.exe" [files or folders...] [--queue] [--start]
```

- One file loads into the editor. Several files or a folder go into the queue.
- `--queue` queues even a single file. `--start` starts the queue right away.

### Without the window: `moflex-studio make`

`moflex-studio.cmd` (in the Studio folder) does a whole job from a Command Prompt, with plain progress lines:

```
moflex-studio make "Ace Ventura (1994).mkv" --conv3d
moflex-studio make "Ace Ventura (1994).mkv" --conv3d low --out D:\3DS
moflex-studio make "Avatar (2009) Half SBS.mkv" --3d --source-type hsbs --tmdb
moflex-studio make --templates
moflex-studio make --help
```

| Option | Meaning |
|---|---|
| `--3d` / `--2d` | what to encode (default: 3D for a 3D source or with `--conv3d`, else 2D) |
| `--source-type T` | `auto` (default), `2d`, `hsbs`, `fsbs` |
| `--conv3d [TEMPLATE]` | 2D to 3D with iw3 first: `best` (default), `high`, `medium`, `low`, or one of yours |
| `--keep-sbs` | keep iw3's side-by-side video |
| `--title`, `--year`, `--category`, `--genres`, `--desc` | the info (default: from the file name) |
| `--tmdb` | look up the info and poster on TMDB (no token needed) |
| `--poster FILE\|URL`, `--bitrate KBPS`, `--out DIR`, `--name NAME` | |
| `--plain` | a plain moflex (no SUPER MOFLEX trailer) |
| `--json` | JSON events instead of plain lines |

It uses Studio's own Python and ffmpeg, so run the window once first to download them. Add the Studio folder to your PATH to type `moflex-studio` from anywhere.

### The backend

```
moflex-studio probe <file>
moflex-studio run <job.json>                 (one JSON event per line, what the window reads)
moflex-studio tmdb-search movie "Title" [year]    (an IMDb id like tt0109040 works too)
moflex-studio iw3-status
```

The job format is documented at the top of `app\moflex_studio.py` (2D to 3D: `"conv3d": {"enabled": true, "template": "best", "keep_sbs": false}`, plus any iw3 setting to change).

---

## How it works

1. **Video file:**
   1. ffmpeg makes a **lossless, video-only AVI**: x264 `qp 0`, each eye letterboxed into 400x240 (3D is 800x240 side by side).
   2. The official moflex encoder runs headless from a one-job queue (`-q`), launched through **RunAsDate** with a 2022 clock because the license has expired.
   3. The AVI has no audio on purpose. With audio in it, Moflex encoders final write runs single-threaded and takes about 45 minutes for a movie; without audio it takes minutes. The audio is added in the next step. (thanks for lenn3 for this discovery)
2. **Assemble** (every input):
   1. Track 1 is normalized and converted to 3DS ADPCM, then written into the moflex in-band.
   2. The version in row 1 becomes the file's own video. Every other version is given the same track 1.
   3. A new **CSXTRA trailer** is written:
      - `NFO0` metadata
      - `ART5` poster
      - `LNG0` track 1 language
      - `SUB1` subtitles (up to 16)
      - `AUD1` audio tracks 2 to 8, one section each, in order
      - `VID1` the other video versions, each a whole moflex with its name
      - `VLB0` the main version's name
      - `VAU0` each version's default audio track
   4. Sections the file already had are copied byte for byte unless you changed them. Big ones (audio, video) are streamed, never loaded into memory.
   5. The result is checked before it's moved into place.

---

## Folder layout

```
gui\                     the window (Avalonia, C#): one app for Windows, macOS and Linux
app\moflex_studio.py     backend
app\tools\               shared SUPER MOFLEX helpers (copies; ./sync_tools.sh refreshes them from moflex-encoder)
app\templates\           Moflex encoder one-job queue templates (2D, 3D)
app\encoder\             Moflex encoder (portable copy; runs under Wine on macOS/Linux)
app\RunAsDate.exe        runs the encoder with a 2022 clock
app\User_CTR.lic         the encoder license
src\icon.ico             the app icon
docs\                    screenshots for this README
package.sh               builds all four downloads into dist\
release.sh               publishes a new version (see below)
```

In a download, the backend sits beside the app: `Moflex Studio\app\` (Windows), `Moflex Studio.app/Contents/MacOS/app/` (macOS), `usr/bin/app/` inside the AppImage.

## Building

On a Mac with the [.NET 10 SDK](https://dotnet.microsoft.com/download) and `mksquashfs` (`brew install squashfs`), `./package.sh` builds every download into `dist/` from the current commit:
`Moflex.Studio.zip` (Windows, one self-contained exe), `Moflex.Studio-macos-arm64.zip` and `-macos-x64.zip` (the .app, ad-hoc signed), and `Moflex.Studio-x86_64.AppImage`.

To run it while developing: `cd gui && dotnet run` (it finds `app/` above it).

## Releasing an update

The app checks `https://www.clownsec.com/studio/` for its system's version file and downloads its package beside it:

| | version file | package |
|---|---|---|
| Windows | `latest.txt` (version, md5) | `Moflex.Studio.zip` |
| macOS | `latest-macos.txt` (version, md5 arm64, md5 x64) | `Moflex.Studio-macos-arm64.zip` / `-macos-x64.zip` |
| Linux | `latest-linux.txt` (version, md5) | `Moflex.Studio-x86_64.AppImage` |

1. Raise `AppVersion` in `gui/MainWindow.cs` (e.g. `"2.7"`) and commit.
2. `./release.sh 2.7 notes.md`
   - Checks the version and that the working tree is clean, and pushes.
   - Runs `package.sh`.
   - Uploads the packages first and the version files last, so nobody is offered a version whose files aren't there yet, and checks every download.
   - Creates GitHub release `v2.7` with all four downloads and your notes.

Running apps see the new version at their next start, or straight away with **Check for updates**.
