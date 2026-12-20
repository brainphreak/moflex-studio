# Moflex Studio

An all-in-one **SUPER MOFLEX** builder for the Nintendo 3DS, for **Windows, macOS and Linux** (the same app and the same features on all three).

Give it a video file, a moflex or a SUPER MOFLEX. It makes a 3DS-ready moflex with:

- the video in **3D or 2D**, from 2D, side-by-side or over-under sources, or from a 2D film made 3D with AI (iw3)
- **track 1 audio** that plays in any player, plus **up to 7 more audio tracks**
- **up to 3 other versions** of the film (a black-and-white cut, say), switchable while watching
- **up to 16 subtitle tracks**
- the film's **info and poster** (from TMDB with one click)
- optionally an installable **CIA**, so the film gets its own icon on the HOME Menu

It works through a queue, so you can line up a whole season and walk away. It updates itself.

Special thanks to lenn3 for discovering that raw AVI without audio prevents the moflex encoder hang at 99%, now things are super fast

![Moflex Studio: the queue converting a film while the next one is set up](docs/queue.png)

---

## Contents

- [What it makes](#what-it-makes)
- [Install](#install)
- [Updating](#updating)
- [Quick start](#quick-start)
- [The window](#the-window)
  - [Video](#video) · [Audio](#audio) · [Subtitles](#subtitles) · [Info + poster](#info--poster) · [Output](#output) · [CIA](#cia) · [Settings](#settings)
- [The queue](#the-queue)
- [How long it takes](#how-long-it-takes)
- [Where files go](#where-files-go)
- [Troubleshooting](#troubleshooting)
- [Command line](#command-line)
- [How it works](#how-it-works)
- [Folder layout](#folder-layout)
- [Building](#building)
- [Releasing an update](#releasing-an-update)
- [Credits](#credits)

---

## What it makes

A **moflex** is the 3DS's own video format (Nintendo's Mobiclip). A **SUPER MOFLEX** is a normal moflex with an extra block of data added at the end of the file (a *trailer*), which the CLOWNSEC player reads. Any other moflex player simply ignores it, so a SUPER MOFLEX still plays everywhere.

| | Any moflex player (including Nintendo's) | CLOWNSEC player |
|---|---|---|
| Video, 3D or 2D | yes | yes |
| Track 1 audio | yes | yes |
| Audio tracks 2–8 (dubs, commentary...) | no | yes, in its SOUND menu |
| Other versions of the film | no (it plays the main one) | yes, VIDEO > Version |
| Subtitles (up to 16) | no | yes |
| Title, year, description, genres, episode info | no | yes |
| Poster | no | yes |

Untick **SUPER MOFLEX** on the Output tab for a plain moflex with only track 1.

---

## Install

Download the one for your computer from the [Releases page](../../releases/latest). Nothing is installed system-wide, and every version updates itself.

| System | Download | Then |
|---|---|---|
| **Windows** 10/11, 64-bit | `Moflex.Studio.zip` | Unzip it anywhere (Desktop, another drive, a USB stick) and run **`Moflex Studio.exe`**. SmartScreen may say "Windows protected your PC" because the app isn't code-signed: click **More info → Run anyway** (once). |
| **macOS** 12 or later, Apple Silicon | `Moflex.Studio-macos-arm64.zip` | Unzip it and move **Moflex Studio** to Applications. The app isn't notarized by Apple, so the first time **right-click it → Open → Open** (or System Settings → Privacy & Security → **Open Anyway**). |
| **macOS**, Intel | `Moflex.Studio-macos-x64.zip` | The same. |
| **Linux** x86-64 | `Moflex.Studio-x86_64.AppImage` | `chmod +x Moflex.Studio-x86_64.AppImage` and run it. Its runtime has FUSE built in (no libfuse2 needed); it only needs the `fusermount` program, which nearly every desktop has (else install `fuse3`). |

### First launch

Studio downloads what it needs by itself, with progress in the status bar at the bottom:

| Tool | Windows | macOS / Linux |
|---|---|---|
| **Python 3.11** | the embeddable one from python.org (about 11 MB) | python-build-standalone (about 70 MB) |
| **ffmpeg + ffprobe** | gyan.dev's build (about 110 MB) | martin-riedl.de's build (about 130 MB) |

When the status bar says **Ready**, you're set. If a download fails, use **Settings → Download missing tools** to try again. That button also gets the optional **open encoder** (see [Settings](#settings)).

### The Mobiclip encoder on macOS and Linux

Nintendo's Mobiclip encoder is a Windows program, so on a Mac or Linux it runs under **Wine**. The output is byte-for-byte the same as on Windows.

- **macOS:** Studio downloads its own Wine (about 230 MB) the first time you encode with Mobiclip. On Apple Silicon, macOS may ask to install **Rosetta** for it: say yes.
- **Linux:** Studio uses your distribution's Wine if you have one; if not, it downloads its own (about 100 MB, no admin rights needed) the first time you encode with Mobiclip.
- Or switch to the **open encoder** in Settings, which runs natively everywhere and needs no Wine.

### Optional

- Paste your own **TMDB token** into **Settings** and click **Save settings**. Without one, *Search TMDB* goes through clownsec.com.
- **Free disk space:** converting a video file writes a temporary lossless AVI of about **8–9 GB for a 90-minute film**. It goes in your temp folder and is deleted when the job ends.

To remove Studio, delete it, and on macOS/Linux also its data folder (see [Where files go](#where-files-go)).

---

## Updating

- At every start Studio checks for a newer version. When there is one, the status bar says so.
- **Settings → Check for updates** (the button then reads **Update to 2.x**) downloads the new version, checks it, and restarts Studio into it. It takes a few seconds.
  - **Windows:** the files in the Studio folder are replaced.
  - **macOS:** the app bundle is replaced and reopened.
  - **Linux:** the AppImage file is replaced and restarted. (If you run Studio some other way, it tells you where to download the new version.)
- Your **settings, queue, Python and ffmpeg are kept**: an update only replaces the app itself.
- It won't update while the queue is running. Finish or stop the queue first.
- **Coming from 1.2 or older on Windows** (no update button yet): download `Moflex.Studio.zip` from the [Releases page](../../releases) once and unzip it over the old folder, with Studio closed. After that, updates come through the button.

---

## Quick start

**A video file → SUPER MOFLEX**

1. Click **Open...** and pick a video file, or drag it onto the window. Studio reads it and fills in sensible defaults: the 3D layout, English audio as track 1, every other audio stream as tracks 2, 3 and so on, the text subtitles (and `.srt` files beside it), the title and year from the file name, and the minutes from its length.
2. Check the tabs. Usually you only touch **Info + poster**: click **Search TMDB** and pick the result.
3. Click **Add to queue**. The editor clears for the next file.
4. Click **Start queue**.

**Edit an existing moflex or SUPER MOFLEX:** open it the same way. You can add, remove, reorder or relabel audio and subtitle tracks, add video versions or choose which is the main one, change the info or poster, or fix quiet audio. The video isn't re-encoded, so this takes seconds.

**A whole TV season:** set up and queue the first episode (search TMDB as **TV episode** and pick the show). Then drag the rest of the season onto the window: each episode gets the show's info and poster and its own episode title. See *Next episodes* under [Info + poster](#info--poster).

**Anime:** pick **Anime episode** or **Anime film** as the type on Info + poster. The film lands on the player's Anime shelf.

**Batch:** drag **several files or a whole folder** onto the window (on Windows also onto the `.exe`). Each one is queued with the defaults above.

**A HOME Menu icon:** tick **Also build a CIA** on the [CIA](#cia) tab before **Add to queue**. Install the `.cia` with FBI.

---

## The window

The **editor** on the left sets up one file at a time, in tabs. The **queue** on the right runs the jobs, with the progress and a log underneath. The window can be resized, maximized and snapped. The editor keeps its size, and the queue and log grow with the window.

The **Source** line at the top shows what was detected:
- **A video file:** its size, frame rate, length, how many audio and subtitle streams it has, and the 3D layout.
- **A moflex:** 2D or 3D, its audio tracks and subtitles, and whether it has a poster.

### Video

![Video tab: a full over-under 3D film with a black-and-white version](docs/tab-video.png)

| Setting | What it does |
|---|---|
| **Source layout** | How the picture is laid out. **Auto** (what was detected), **2D**, **Half SBS** (each eye squeezed to half width), **Full SBS** (each eye full width), **Half over-under** (each eye squeezed to half height), or **Full over-under** (each eye full height; the top picture is the left eye). Auto spots side-by-side from the picture's shape or "SBS" in the file name. Over-under is detected **only from the file name** ("OU", "HOU", "FOU", "TAB", "over-under", "top and bottom"), since a tall picture alone may just be a phone video. Set it yourself if Auto guesses wrong. |
| **Output** | **3D** (two 400x240 eyes) or **2D** (one 400x240 picture). 2D from a 3D source uses the left eye. For a moflex input this only sets the 3D flag the player reads; the video isn't changed. |
| **Bitrate** | Video bitrate in kbps. 1400 (the default) is the official 3D setting. |
| **2D → 3D (iw3)** | Makes a **2D** source 3D (see below). Pick a template; **Settings...** shows every setting. **Keep the 3D side-by-side video** saves iw3's full-size SBS file beside the output (otherwise it's deleted). **Install iw3...** appears when iw3 isn't installed. |

The picture is always **letterboxed, never stretched**, so its shape is kept. Sources above 30 fps are halved (60 → 30). The note under the settings says exactly what will happen to this file.

#### 2D to 3D

With **2D → 3D (iw3)** ticked, a 2D film becomes a real 3D moflex. [iw3](https://github.com/nagadomi/nunif) estimates the depth of every frame of the **full-size** picture with an AI depth model on your graphics card, and draws the two eyes. The result is then encoded like any full side-by-side source. Audio and subtitles still come from the original file.

| Template | Model | For |
|---|---|---|
| **Best quality (top graphics card)** | Distill-Any-Depth Large | the default; tuned by hand for the 3DS |
| **High quality** | Distill-Any-Depth Base | |
| **Medium quality** | Distill-Any-Depth Small | |
| **Low quality (low-end graphics card)** | Distill-Any-Depth Small, lighter depth and warp | |

![2D to 3D settings](docs/dlg-iw3.png)

- **Settings...** shows every iw3 setting: the depth model, 3D strength, convergence, method, edge fix, depth antialiasing, flicker reduction, the output video's quality, and processing options. **Use for this video** changes them for this video only. **Save as template...** keeps them as a template of your own, listed with the others. Any model iw3 knows can be typed in, e.g. `VDA_L` (Video Depth Anything).
- **Every converted file says how it was made.** Its info gets a line like `conv3d=iw3 best: Distill_Any_L d1.7 c0.65 sod_v1 mlbw_l2s r512 e3/1 ema0.99`. A changed template shows as `best (changed)`, so a file made with a smaller model can always be told apart.
- **Install iw3...** installs iw3 into Studio's own data folder: a private Python, PyTorch with graphics-card support (NVIDIA, or Intel Arc / Core Ultra Arc graphics, on Windows/Linux; the Apple GPU on a Mac), and the models you pick. That's **several GB**. **Use my iw3...** (Settings tab) points Studio at an iw3 you already have; one in `Documents/iw3` is found by itself. **Models...** downloads or deletes depth models.
- **It's slow.** An RTX 4090 runs Best at about 0.6x real time (a 1-minute 1080p clip took 2:34 in all, 1:20 with Low), so a 2-hour film takes roughly 3 hours. An NVIDIA card is strongly recommended. Intel Arc graphics (an Arc card, or a Core Ultra's built-in Arc) get Intel's PyTorch instead, chosen by itself; that's new and not timed yet. Without a supported graphics card iw3 runs on the processor, many times slower. Installed iw3 before Studio knew about Intel graphics? At its next start Studio notices and offers to switch to Intel's PyTorch (about 3 GB; the depth models stay). If the iw3 it uses is your own (say iw3's Windows package with NVIDIA's PyTorch), it offers to install its own iw3 with Intel's PyTorch instead and takes over your depth models, leaving your iw3 untouched. The 2D → 3D panel shows what iw3 really runs on (Studio asks PyTorch at each start and after installing): NVIDIA GPU, Intel GPU, Apple GPU or processor only. If PyTorch can't reach the card, almost always an outdated graphics driver, Studio says so and names the driver to install: iw3 would otherwise quietly run on the processor.

#### Other versions of the film

Up to 4 versions in all, e.g. a colour and a black-and-white master. All must share one timeline: the player switches at the same moment in the film.

- The list starts with **this file's video**. **Row 1 is the main version** (marked *main*): the file's normal video, what every player shows. The other rows are for the CLOWNSEC player, which switches between them with **VIDEO > Version**.
- **Add file...** adds a video file (encoded exactly like the main one: the same 2D/3D output and bitrate) or a moflex (used as it is; it must have the same size and 2D/3D mode). **Layout** is that file's own picture layout, like *Source layout* above.
- **Name** each version, this file's own too, in up to 7 characters (`B&W`, `COLOR`, `IMAX`): select a row, type the name and click **Update selected**. That's what the player's Version menu shows.
- **Default audio** is the track the player switches to with that version (the **Audio** column). Every version starts at Track 1. The viewer can still pick any track afterwards. It follows its track when you reorder the Audio list, and falls back to Track 1 if that track is removed.
- **A version brings its own audio and subtitles.** When you add a video file, its audio and text subtitle streams appear in the Audio and Subtitles "add" boxes (labelled *Version N*), and the ones in a language the film doesn't have yet go straight into the lists. Removing the version removes them again.
- **Up / Down** reorder the list. Move a version to row 1 to make it the main one; on a SUPER MOFLEX that only swaps the videos around, without re-encoding. **Remove** drops a version (this file's own video can't be removed).
- Each version adds roughly the main video's size again.

### Audio

| A video file | A moflex / SUPER MOFLEX |
|---|---|
| ![Audio tab for a video file](docs/tab-audio.png) | ![Audio tab for a SUPER MOFLEX](docs/tab-audio-moflex.png) |

- **Track 1** is the audio inside the video stream, which plays in **any** moflex player.
  - **A video file:** pick one of its audio streams, **Other file...** (any video or audio file), or **Silent**.
  - **A moflex:** **Keep as it is**, **Keep, but fix the loudness** (for quiet files), or **Other file...**.
  - **Language** is saved in the file with it.
- **Tracks 2–8** go into the SUPER MOFLEX trailer. Only the CLOWNSEC player plays them; you switch in its SOUND menu.
  - The list shows them in order. Every other audio stream of a video file is added automatically; a SUPER MOFLEX keeps the tracks it has.
  - To add one, choose it in the box under the list (a track the file already has, a stream of the source, or **Other file...**), set its **Label** and click **Add track**. Select a row to change it, then **Update selected**. **Up / Down / Remove** manage the list.
  - **Label** is what the player shows, in 2–3 letters: `JPN`, `COM` for commentary, `DUB`...
  - Each track adds about 160 MB per hour.
- **Offset** shifts an audio file that doesn't line up with the video, in seconds. Negative means the audio starts earlier.
- Every new track is **loudness-normalized** (EBU R128, -16 LUFS), so the tracks sound equally loud.

### Subtitles

![Subtitles tab](docs/tab-subtitles.png)

- The list is what goes into the file, **in order. The first track is the default.** Up to **16** tracks, each under 1 MB.
- **Add from:**
  - a **text** subtitle stream of the source
  - a track the SUPER MOFLEX already has
  - a **.srt / .ass / .ssa file** (ASS styling is kept)
  - a text stream of **another video file**
- **Label** is what the player shows (`ENG`, `SPA`, `SDH`, `FRC` for forced...). **Offset** shifts the timing in seconds.
- Select a row, change its label or offset and click **Update selected**. **Up / Down** reorder.
- For a video file, subtitle files beside it with the same name (`Movie.eng.srt`, `Movie.spa.srt`) are added automatically.
- **Image subtitles (PGS, VobSub) can't be used directly.** They show as *(image: needs OCR)*. Convert them to `.srt` with an OCR tool first, then add the file.

### Info + poster

![Info + poster tab after a TMDB search](docs/tab-info.png)

**Search TMDB**
1. Choose the **type** (see below), check the search text (it starts as the title) and click **Search TMDB**. An IMDb id (`tt0109040`) or an imdb.com link works too.
2. Pick a result from the list. The title, year, genres, minutes, date and description are filled in, and the TMDB poster when the file has none.

**Type and Category**

| Type | Saved as | Shelf (Category) |
|---|---|---|
| Movie | movie | Movies |
| TV episode | episode | TV Shows |
| Anime episode | episode | Anime |
| Anime film | movie | Anime |
| Short | short | Shorts |
| Music video | music video | Music Videos |

- **Type** is what the video *is*. **Category** is the shelf it sits on in the CLOWNSEC player. The shelf follows the type, unless you pick a shelf of your own such as **Concerts**; then it stays put. Both are saved in the file.
- A TV episode or anime episode searches TMDB's TV shows; the others search its films.
- Opening a file saved as an episode or movie on the Anime shelf selects Anime episode or Anime film again.

**TV and anime episodes**
1. Set **S** (season) and **E** (episode) next to the search box *before* picking the show, so that episode's title and description are fetched too.
2. Picking the show fills in the episode's own **S**, **E** and title on the **Episode** row. That's what is saved in the file and used in its name, and you can change it there.
3. Both are filled in automatically when the file name has `S01E05` or `1x05` in it.
4. The file name always uses two digits: `S01e05`, never `S1e5`, so episodes sort in the right order everywhere.
- **Specials:** season **0** holds a show's specials (`S00e03`), and episode **0** is a season's special (`S04e00`). Both are saved and shown as episodes of the show.
- **Next episodes:** after you queue an episode, a box appears at the bottom of this tab: *Next episodes: use the info and poster of ...*. While it's ticked, every episode you open or drop next gets the same show title, year, genres, category, format and poster. The season and episode come from each file's name, or count up from the last one. If you picked the show from TMDB, each episode's title and description are fetched too. That makes a whole season one drag and drop. Untick it to stop. If some of the dropped files are already in the queue (an old season folder dropped again for one new episode, say), Studio asks whether to skip them or convert them again. A movie file is never touched by it.

**The other fields**
- **Genres:** type them, or click **Genres...** to tick them from a list (TMDB's film and TV genres, plus Anime). The list ticks what the box already has; genres you typed that aren't in the list are kept.

  ![Genres list](docs/dlg-genres.png)

- **Minutes** comes from the length of the file. TMDB's number is only used when the length can't be read.
- **Format:** `converted` for 2D→3D conversions, `native` for real 3D.
- **Poster:**
  - **Image...** uses your own picture (PNG, JPEG or WebP), e.g. your own "in 3D" artwork.
  - **None** removes it. **Keep original** keeps the one the file already has.
  - It's stored at 132x188, **stretched, not cropped**.
- **Leave the title empty** to keep the file's current info unchanged.
- **Everything is stored inside the file** (type, show, season, episode and episode title with the rest), so the CLOWNSEC player and Big Top know what a file is even after it's renamed. Files made before Studio 1.7 only have their name to go on: open one and add it to the queue to store its info (seconds, no re-encode).

### Output

![Output tab](docs/tab-output.png)

- **Folder:** empty means next to the source file. (Settings sets the starting folder.)
- **File name:** empty means automatic. The automatic name is shown underneath and follows the catalog convention:
  - Movies: `Title (YEAR) (3D) (S).moflex`
  - Episodes: `Show (YEAR) (3D) (S) - S01e05 - Episode Title.moflex`
- **SUPER MOFLEX:** untick it for a plain moflex (track 1 only, no trailer).
- **When editing a moflex in place, replace the original file:** otherwise, when the name would be the same, the new file is saved beside it as `... (edited).moflex`.
- **Also save the poster beside the moflex:** a `.jpg` with the same name. Studio remembers your choice.
- **Over 4 GB:** a 3DS SD card is FAT32, which can't hold a file of 4 GB or more. Studio refuses such a job when you add it, and checks again before writing. Lower the bitrate, or drop audio tracks or versions.

### CIA

![CIA tab with the auto icon and banner](docs/tab-cia.png)

Builds an installable **CIA** from the finished moflex, so the film shows up on the HOME Menu with its own icon and banner. Install it with FBI. What Studio needs for it downloads the first time you build a CIA: [makerom](https://github.com/3DSGuy/Project_CTR), the CLOWNSEC Player kit, and [VidInjector9002-CLI](https://github.com/FoofooTheGuy/VidInjector9000) by FoofooTheGuy (for its banner frame; on Apple Silicon Macs it runs under Rosetta).

- **Player:**

  | | CLOWNSEC Player (recommended, the default) | Nintendo video player |
  |---|---|---|
  | What it is | a single-title CLOWNSEC Player that opens on the CIA's film list | the 3DS's own video app |
  | Plays | everything in a SUPER MOFLEX: subtitles, audio tracks, versions, resume, the film's info | the video with track 1 only |
  | Notes | | It stops about 2 seconds before the end of a file with SUPER MOFLEX extras, so its copy leaves them out. |

- **Also build a CIA when the moflex is done:** off by default. The `.cia` is saved next to the moflex, with the same name. The queue then shows one more stage, **CIA**.
- **CIA only:** for a moflex that's already finished. Studio doesn't make a new moflex; it packs the one you opened. The `.cia` goes next to it, or into the Output tab's folder if one is set.
- **HOME name / HOME long name / Publisher:** the app's names on the HOME Menu (under the icon, and on the top screen). They're filled in from *Info + poster*, or the file's own info: the title, and the title and year (an episode: `S01E02` and its title). Change them as you like; the long name can be blank.
- **Icon and banner:** the previews show exactly what goes into the CIA. **Auto** draws them for you: from the poster and title when there's a poster, or a coloured tile with the title (and its initials on the icon) when there isn't. **Image...** uses your own picture (PNG, JPEG or WebP) instead, cropped to fill (icon 48x48, banner 200x120). The banner gets the film-reel border.
- **Title ID:** worked out from the names, so building the same film again installs over the old CIA instead of beside it.

#### Several films in one CIA

![Several films in one CIA](docs/dlg-multi-cia.png)

One CIA with up to **27 films or episodes**, e.g. a whole season or a film series.

- **Add films...** adds moflex files; **Up / Down** put them in order and **Remove** drops one.
- Select a film to change its **title** in the list and its **picture**: **Image...**, or **Auto** (its poster, or a drawn one when it has none). Your files aren't changed: the edits go into the CIA's copy.
- **Player** chooses the CLOWNSEC Player (its film list, with each film's title and poster) or the Nintendo player (its menu, with each film's title and banner picture).
- The HOME names, icon and banner work as on the CIA tab. They're filled in from the first film's title and "N films".
- The films must come to **under 4 GB in all** (the SD card is FAT32); the counter shows how much is used.
- **Add to queue** adds it like any job.

### Settings

![Settings tab](docs/tab-settings.png)

- **TMDB token:** the *API Read Access Token* from <https://www.themoviedb.org/settings/api>. It's kept only in Studio's `settings.json` on your computer. Without one, searches go through clownsec.com.
- **Bitrate / Output folder:** the defaults for new jobs.
- **Encoder:**
  - **Mobiclip (Nintendo's, best quality)**, the default: the official encoder, from a lossless AVI, 2 passes. On macOS and Linux it runs under Wine.
  - **Open encoder (any system, open source)**: Mobipeg-MOFLEX with the clownsec patches. It reads the source directly (no lossless AVI), runs natively on all three systems and needs no licence or Wine. Get it with **Download missing tools**.
- **Remember the last output folder:** when ticked (the default), new jobs start in the folder you last used, even after a restart. Untick it to always start at *Output folder* above.
- **Tools:** shows what Studio found: Python, ffmpeg, the Mobiclip encoder (with RunAsDate and its licence), the open encoder and iw3.
  - **Install iw3... / Use my iw3... / Models...:** 2D to 3D, see [2D to 3D](#2d-to-3d).
  - **Download missing tools** fetches Python, ffmpeg and the open encoder again if any are missing.
  - **Open app folder** opens Studio's data folder (settings, queue, logs, tools).
  - **Check for updates** / **Update to 2.x**, and the version you're running: see [Updating](#updating).

---

## The queue

| Button | What it does |
|---|---|
| **Add to queue** | Adds the editor's settings as a job, then clears the editor. |
| **Edit** (or double-click) | Loads a job back into the editor. The button becomes **Update item**; **Cancel edit** discards your changes. The running job can't be edited. |
| **Remove / Up / Down** | Manage the jobs. Shift-click or Ctrl-click (Cmd-click on a Mac) selects several, so Remove takes them all at once. The Delete key removes too (Backspace on a Mac). |
| **Clear done** | Removes the jobs that are done. |
| **Clear all** | Removes every job except a running one, after asking. Only the list is cleared: converted files stay where they are. |
| **Start queue** | Runs every Pending job, top to bottom. Interrupted jobs run again. If some jobs are marked Error or Stopped and there are new ones too, Studio asks whether to retry them as well; with nothing else to do, Start retries them. If the editor holds a file that isn't queued yet, Studio asks whether to add it first. |
| **Pause / Resume** | Freezes the running job, the encoder included, exactly where it is. Resume carries on from there with nothing lost. |
| **Stop** | Ends the running job and deletes its temporary files. Its status becomes **Stopped**, and Start runs it again from the beginning. |

- **Status colours:** green is done, red is an error (hover over it for the reason), orange is stopped, interrupted or paused.
- Double-click a **Done** job to show its file in Explorer / Finder / your file manager. Hover over any job to see its source, output and any error.
- **The queue is saved all the time** (`queue.json`). If Studio, the computer or the power dies mid-job, reopen Studio: the interrupted job is back to Pending and the finished ones stay done. Click Start to carry on. Studio writes the file again when it closes, so to empty the queue use **Clear all** rather than deleting `queue.json` while Studio is open.
- **A crash never leaves anything running.** ffmpeg, the encoder (and Wine) are tied to Studio and end with it. Leftover temporary files are deleted the next time Studio starts.
- **Length check:** if the source's audio runs longer than its video (an interrupted 2D-to-3D conversion, for example), the extra audio is cut so it ends with the picture, and the job finishes as **Done - check log** with a warning saying how much was cut. There's also a warning when the video comes out more than 2 seconds shorter than the source says.
- The log under the progress bar shows each job's details. Each job also gets its own log file in the data folder's `logs`.

### Progress stages

For a video file with the Mobiclip encoder:

| Stage | What happens | Progress shown |
|---|---|---|
| **1/3 AVI** | Decodes the source and writes a lossless 400x240 (2D) or 800x240 (3D) AVI | real %, time left, speed |
| **2/3 Encoding** | The Mobiclip encoder, 2 passes | an estimate (the encoder reports nothing until it's done) |
| **3/3 Building** | Track 1 normalized and converted, other audio tracks, subtitles, poster, info, the trailer | per step |

- With the **open encoder** there's no AVI stage: **1/2 Encoding** reads the source directly.
- **2D → 3D** adds an **iw3** stage first.
- Each other version made from a video file adds its own AVI and Encoding stages before Building, so a film with a B&W version shows 1/5 to 5/5.
- A moflex input only goes through **Building** (plus those stages if you add a version from a video file).
- **Also build a CIA** adds a last **CIA** stage (a few seconds to a minute).

On Windows the Mobiclip encoder starts hidden in the system tray. Click its tray icon to watch it if you like, but don't close it: that ends the encode.

---

## How long it takes

Measured on a 32-thread PC (Windows) for a 76-minute 1080p HEVC full-SBS film with two audio tracks:

| Stage | Time |
|---|---|
| Lossless AVI | ~5½ min |
| Mobiclip encode (3D, 1400 kbps, 2 passes) | ~4½ min |
| Building (two 76-min tracks normalized and converted, poster, info) | ~7 min |
| **Total** | **~17 min** |

Editing an existing moflex takes a few seconds. Each new audio track takes about a minute per hour of audio. Each other version made from a video file costs about as long again as the main AVI and encode. Mobiclip under Wine on an Apple Silicon Mac runs about as fast as on Windows.

---

## Where files go

- **The finished moflex (and CIA):** the Output folder, or next to the source. It's written under a temporary name and renamed only when complete, so a half-written file never shows up.
- **Temporary work:** your system's temp folder (`%TEMP%` on Windows), in a `moflex_studio_*` folder holding the lossless AVI (several GB for a film). It's deleted when the job finishes or is stopped, or at the next start after a crash.
- **Studio's data folder:** settings, the queue, downloaded tools, logs and the CIA art:

  | | Data folder |
  |---|---|
  | Windows | the `app` folder inside the Studio folder |
  | macOS | `~/Library/Application Support/Moflex Studio/` |
  | Linux | `~/.local/share/moflex-studio/` (or `$XDG_DATA_HOME/moflex-studio`) |

  Inside: `settings.json`, `queue.json`, `error.log`, `logs/` (one log per job), `python/`, `bin/` (ffmpeg, ffprobe, the open encoder, makerom...), `cia_art/`, `iw3/` and `iw3_templates.json` when iw3 is installed, and on macOS `wine/`. **Settings → Open app folder** opens it.

---

## Troubleshooting

| Problem | Fix |
|---|---|
| "Python / ffmpeg missing" | **Settings → Download missing tools**. The first run needs internet access. |
| "the moflex encoder is already open" | Close the Moflex Encoder window (or end it in Task Manager). Only one encoder can run at a time. |
| "3D output needs a 3D source" | The file looks 2D. Set **Video → Source layout** to a side-by-side or over-under layout, or choose 2D output. |
| An over-under film shows as 2D | Over-under is only detected from the file name. Pick **Half / Full over-under** in Source layout, or put `OU` in the name. |
| macOS: "Moflex Studio can't be opened" / "is damaged" | Right-click → **Open**, or System Settings → Privacy & Security → **Open Anyway**. If it still says damaged: `xattr -dr com.apple.quarantine "/Applications/Moflex Studio.app"`. |
| Linux: the AppImage won't start ("No suitable fusermount binary") | Install your distribution's `fuse3` package, or run it with `--appimage-extract-and-run`. |
| A subtitle stream shows "(image: needs OCR)" | It's PGS/VobSub. Convert it to `.srt` with an OCR tool and add the file instead. |
| "subtitle N is ... bytes, over 1 MiB" | Split or clean the subtitle file. The player won't load a track over 1 MB. |
| Search TMDB finds the wrong film | Search by its IMDb id (`tt0109040`, or paste the imdb.com link). |
| "The output would be about N GB, over the 4 GB..." | A 3DS SD card is FAT32 and can't hold a 4 GB file. Lower the bitrate, or drop audio tracks or video versions. |
| "video version N is WxH but the main one is ..." | Every version must be encoded the same way. Use a video file (Studio encodes it to match) or a moflex made with the same 2D/3D output. |
| "Update failed: ..." | Check the internet connection and try **Settings → Check for updates** again. A damaged download is detected and never installed. |
| SmartScreen blocks the exe | **More info → Run anyway**. Or right-click the zip → Properties → **Unblock** before unzipping. |
| Something odd happened | Look in `error.log` (**Settings → Open app folder**). Studio logs unexpected errors there instead of closing, and each job's log is in `logs/`. |

---

## Command line

### The window

```
"Moflex Studio.exe" [files or folders...] [--queue] [--start]                          Windows
"/Applications/Moflex Studio.app/Contents/MacOS/Moflex Studio" [files...] [--queue] [--start]   macOS
./Moflex.Studio-x86_64.AppImage [files...] [--queue] [--start]                         Linux
```

- One file loads into the editor. Several files or a folder go into the queue.
- `--queue` queues even a single file. `--start` starts the queue right away.

### Without the window: `make`

The backend does a whole job from a terminal, with plain progress lines. Run the window once first, so Python and ffmpeg are downloaded.

- **Windows:** `moflex-studio.cmd` in the Studio folder (add the folder to your PATH to type `moflex-studio` anywhere):
  ```
  moflex-studio make "Ace Ventura (1994).mkv" --conv3d
  ```
- **macOS:** Studio's own Python, with the data folder set:
  ```
  D="$HOME/Library/Application Support/Moflex Studio"
  MOFLEX_STUDIO_DATA="$D" "$D/python/bin/python3" "/Applications/Moflex Studio.app/Contents/MacOS/app/moflex_studio.py" make "Film (1994).mkv"
  ```
- **Linux:** the same with `D=~/.local/share/moflex-studio`. The backend is inside the AppImage: `./Moflex.Studio-x86_64.AppImage --appimage-extract` unpacks it to `squashfs-root/usr/bin/app/moflex_studio.py`.

Examples:

```
moflex-studio make "Ace Ventura (1994).mkv" --conv3d
moflex-studio make "Ace Ventura (1994).mkv" --conv3d low --out D:\3DS
moflex-studio make "Avatar (2009) Half SBS.mkv" --tmdb --no-extra-audio
moflex-studio make "Big Buck Bunny (2008) Full OU.mkv" --3d --source-type fou
moflex-studio make "Show S01E02.mkv" --2d --audio 1 --add-audio 2::label=JPN -o "D:\3DS\Show S01E02.moflex"
moflex-studio make "Film.mkv" --encoder open --bitrate 1500 --save-job film.json
moflex-studio make --templates
moflex-studio make --help
```

Only the source is needed; every option defaults to what the window would choose for a newly opened file. `make --help` lists them all:

| Options | Meaning |
|---|---|
| `--3d` / `--2d`, `--source-type T`, `--bitrate KBPS`, `--encoder mobiclip\|open` | the video (`T` = `auto`, `2d`, `hsbs`, `fsbs`, `hou`, `fou`) |
| `--version FILE[::label=B&W,type=hsbs,audio=2]`, `--main-label NAME` | other versions of the film |
| `--conv3d [TEMPLATE]`, `--model M`, `--iw3 KEY=VALUE`, `--keep-sbs`, `--templates` | 2D to 3D with iw3 |
| `--audio N`, `--audio-file FILE[:N]`, `--audio-offset S`, `--lang CODE`, `--normalize` | track 1 |
| `--add-audio N\|FILE[:N][::label=COM,lang=eng,offset=0.5]`, `--no-extra-audio` | tracks 2–8 |
| `--sub N\|FILE[:N][::label=eng,offset=-1.2]`, `--no-subs` | subtitles |
| `--title`, `--year`, `--genres`, `--desc`, `--runtime`, `--date`, `--category`, `--format` | the info |
| `--season`, `--episode`, `--eptitle`, `--show-desc` | a TV episode |
| `--tmdb`, `--poster FILE\|URL`, `--no-poster` | TMDB and the poster |
| `-o FILE`, `--out DIR`, `--name NAME`, `--overwrite`, `--plain` | the output |
| `--save-job FILE`, `--keep-work`, `--json` | a job file instead of running; keep the work folder; JSON events |

### The backend's own commands

```
moflex-studio probe <file>                          the source's streams and info (JSON)
moflex-studio run <job.json>                        one job; one JSON event per line (what the window reads)
moflex-studio tmdb-search movie|tv "Title" [year]   (an IMDb id like tt0109040 works too)
moflex-studio export-art <file.moflex> <out.png>    a SUPER MOFLEX's poster
moflex-studio iw3-status                            2D to 3D: iw3, its models and templates
```

The job format is documented at the top of `app/moflex_studio.py`.

---

## How it works

1. **A video file:**
   1. ffmpeg makes a **lossless, video-only AVI**: x264 `qp 0`, each eye letterboxed into 400x240 (3D is 800x240 side by side). With 2D → 3D, iw3 first makes a full side-by-side video from the 2D one.
   2. The official Mobiclip encoder runs headless from a one-job queue (`-q`), started through **RunAsDate** with a 2022 clock because its licence has expired. On macOS and Linux it runs under Wine.
   3. The AVI has no audio on purpose. With audio in it, the encoder's final write runs single-threaded and takes about 45 minutes for a film; without audio it takes minutes. The audio is added in the next step. (Thanks to lenn3 for this discovery.)
   4. With the open encoder instead, `moflex-ffmpeg` reads the source and writes the moflex directly.
2. **Assemble** (every input):
   1. Track 1 is normalized, converted to 3DS ADPCM and written into the moflex itself.
   2. The version in row 1 becomes the file's own video. Every other version gets the same track 1.
   3. A new **CSXTRA trailer** is written after the video:
      - `NFO0` the info (title, type, season/episode, genres, description...)
      - `ART5` the poster
      - `LNG0` track 1's language
      - `SUB1` subtitles (up to 16)
      - `AUD1` audio tracks 2 to 8, one section each, in order
      - `VID1` the other video versions, each a whole moflex with its name
      - `VLB0` the main version's name
      - `VAU0` each version's default audio track
   4. Sections the file already had are copied byte for byte unless you changed them. Big ones (audio, video) are streamed, never loaded into memory.
   5. The result is checked before it's moved into place.
3. **CIA** (optional): makerom packs the moflex with the CLOWNSEC Player kit (or as a Nintendo video app, with VidInjector9002-CLI's banner frame), plus the icon and banner Studio drew.

---

## Folder layout

```
gui/                     the window (Avalonia, C#): one app for Windows, macOS and Linux
app/moflex_studio.py     the backend (Python)
app/tools/               shared SUPER MOFLEX helpers (copies; ./sync_tools.sh refreshes them from moflex-encoder)
app/templates/           Mobiclip encoder one-job queue templates (2D, 3D)
app/encoder/             the Mobiclip encoder (portable copy; runs under Wine on macOS/Linux)
app/RunAsDate.exe        runs the encoder with a 2022 clock
app/User_CTR.lic         the encoder licence
moflex-studio.cmd        the command line on Windows
src/icon.ico             the app icon
docs/                    the screenshots in this README
package.sh               builds all four downloads into dist/
release.sh               publishes a new version (see below)
```

In a download, the backend sits beside the app: `Moflex Studio/app/` (Windows), `Moflex Studio.app/Contents/MacOS/app/` (macOS), and `usr/bin/app/` inside the AppImage.

---

## Building

On a Mac with the [.NET 10 SDK](https://dotnet.microsoft.com/download) (in `~/.dotnet`) and `mksquashfs` (`brew install squashfs`; no Homebrew yet? install it first with `/bin/bash -c "$(curl -fsSL https://raw.githubusercontent.com/Homebrew/install/HEAD/install.sh)"`, from [brew.sh](https://brew.sh)), `./package.sh` builds every download into `dist/` from the current commit (the backend is taken from git, so only committed files ship):

| File | What it is |
|---|---|
| `Moflex.Studio.zip` | Windows: `Moflex Studio/Moflex Studio.exe` (one self-contained file) + `app/` |
| `Moflex.Studio-macos-arm64.zip`, `Moflex.Studio-macos-x64.zip` | `Moflex Studio.app`, ad-hoc signed |
| `Moflex.Studio-x86_64.AppImage` | Linux |

`OUT=` and `WORK=` move the output and the build files elsewhere (both get big).

To run it while developing: `cd gui && dotnet run` (it finds `app/` above it). Settings and tools go in the normal data folder for your system; set `MOFLEX_STUDIO_DATA` to use another one.

For screenshots, `MOFLEX_STUDIO_SNAP=<folder>` renders every tab and dialog to PNGs and quits; `MOFLEX_STUDIO_SNAP_README=<demo folder>` sets up the states used in this README (see `gui/Snapshot.cs` for the demo files it expects).

---

## Releasing an update

Studio checks `https://www.clownsec.com/studio/` for its system's version file, and downloads its package from beside it:

| | Version file | Package |
|---|---|---|
| Windows | `latest.txt` (version, md5) | `Moflex.Studio.zip` |
| macOS | `latest-macos.txt` (version, md5 arm64, md5 x64) | `Moflex.Studio-macos-arm64.zip` / `-macos-x64.zip` |
| Linux | `latest-linux.txt` (version, md5) | `Moflex.Studio-x86_64.AppImage` |

1. Raise `AppVersion` in `gui/MainWindow.cs` (e.g. `"2.7"`) and commit.
2. `./release.sh 2.7 notes.md`
   - Checks that the version matches and the working tree is clean, and pushes.
   - Runs `package.sh`.
   - Uploads the packages first and the version files last, so nobody is offered a version whose files aren't there yet, and checks every download's md5 on the server.
   - Creates the GitHub release `v2.7` with all four downloads and your notes.

Running copies see the new version at their next start, or straight away with **Check for updates**.

---

## Credits

- **lenn3**, for discovering that a raw AVI without audio stops the moflex encoder hanging at 99%.
- [VidInjector9000](https://github.com/FoofooTheGuy/VidInjector9000) by FoofooTheGuy (VidInjector9002-CLI, the banner frame for CIAs).
- [makerom](https://github.com/3DSGuy/Project_CTR) (Project_CTR) for building CIAs.
- The open encoder is built on [Mobipeg-MOFLEX](https://github.com/Oldhimaster1/Mobipeg-MOFLEX) by Movie Bot (GPL-2.0), with the clownsec patches.
- [iw3](https://github.com/nagadomi/nunif) by nagadomi (MIT) for 2D to 3D.
- [ffmpeg](https://ffmpeg.org/) (builds by gyan.dev and martin-riedl.de), [python-build-standalone](https://github.com/astral-sh/python-build-standalone), [Wine](https://www.winehq.org/) (macOS builds by Gcenx), [Avalonia](https://avaloniaui.net/), [SkiaSharp](https://github.com/mono/SkiaSharp) and the [Inter](https://rsms.me/inter/) font.
- Film info and posters from [TMDB](https://www.themoviedb.org/). This product uses the TMDB API but is not endorsed or certified by TMDB.
- The screenshots use *Big Buck Bunny* (2008), © Blender Foundation, [CC BY 3.0](https://creativecommons.org/licenses/by/3.0/).
