// the queue: rows, queue.json, running the backend's `run job.json` (JSON event lines), pause / stop
using System.Diagnostics;
using System.Text;

namespace MoflexStudio;

using Dict = Dictionary<string, object>;

partial class MainWindow
{
    static string QName(QItem q)
    {
        var films = J.A(J.G(J.G(q.Job, "cia"), "movies"));
        if (films.Length > 0) return "CIA: " + J.S(J.G(J.G(q.Job, "cia"), "name")) + "  (" + films.Length + " films)";
        var md = J.G(q.Job, "metadata");
        string t = J.S(J.G(md, "title"));
        var se = J.A(J.G(md, "season_episode"));
        if (t != "") return t + (se.Length == 2 ? string.Format(" S{0:00}E{1:00}", J.I(se[0]), J.I(se[1])) : "") + (J.S(J.G(q.Job, "output")) == "3d" ? "  (3D)" : "  (2D)");
        return Path.GetFileName(J.S(J.G(q.Job, "source")));
    }

    void AddQueueItem(QItem q)
    {
        q.Lvi = new Row(QName(q), q.Status) { Tag = q };
        queue.Add(q); lvQueue.Add(q.Lvi); RefreshQ(q);
    }

    void RefreshQ(QItem q)
    {
        q.Lvi[0] = QName(q);
        q.Lvi[1] = q.Status;
        q.Lvi.Tip = J.S(J.G(q.Job, "source")) + (q.Output != "" ? "\n-> " + q.Output : "") + (q.Error != "" ? "\n" + q.Error : "");
        q.Lvi.Fore = q.Status.StartsWith("Error") ? Pal.Firebrick : q.Status.StartsWith("Done") ? Pal.SeaGreen
            : q.Status == "Stopped" || q.Status == "Interrupted" || q.Status == "Paused" ? Pal.DarkOrange : Pal.Text;
    }

    QItem SelectedQ() => lvQueue.Selected?.Tag as QItem;

    async Task EditSelected()
    {
        var q = SelectedQ(); if (q == null) return;
        if (q == running) { SetStatus("That item is running; stop the queue to edit it."); return; }
        if (!File.Exists(J.S(J.G(q.Job, "source")))) { SetStatus("The source file is gone."); return; }
        if (J.A(J.G(J.G(q.Job, "cia"), "movies")).Length > 0) { SetStatus("A several-films CIA can't be edited: remove it and make it again."); return; }
        SetStatus("Loading queue item...");
        await LoadIntoEditor(q.Probe, J.Clone(q.Job));
        editing = q;
        btnAdd.SetText("Update item"); btnCancelEdit.IsVisible = true; lblEditing.Text = "Editing: " + QName(q);
        SetStatus("");
    }

    void RemoveSelected()
    {
        foreach (var it in lvQueue.SelectedRows)
        {
            var q = (QItem)it.Tag;
            if (q == running) { SetStatus("Stop the queue to remove the running item."); continue; }
            if (q == editing) ClearEditor();
            queue.Remove(q); lvQueue.Remove(it);
        }
        SaveQueue();
    }

    // everything that isn't running; the queue was hundreds of items long for some users, removable only by hand
    async Task ClearAllQ()
    {
        var gone = queue.Where(q => q != running).ToList();
        if (gone.Count == 0) return;
        var r = await MsgBox.Show(this, "Remove all " + gone.Count + " items from the queue" + (running != null ? " (except the one running)" : "") +
            "?\n\nConverted files stay where they are: only the list is cleared.", "Clear all", "Remove all", "Cancel");
        if (r != "Remove all") return;
        foreach (var q in gone) { if (q == editing) ClearEditor(); queue.Remove(q); lvQueue.Remove(q.Lvi); }
        SaveQueue();
    }

    // Start retries failed and stopped items too: ask first when there is also new work, so a long-forgotten
    // pile of them isn't converted again unasked
    async Task StartQueueAsking()
    {
        if (queueActive) return;
        int old = queue.Count(q => q.Status == "Stopped" || q.Status.StartsWith("Error"));
        bool fresh = queue.Any(q => q.Status == "Pending" || q.Status == "Interrupted");
        bool retry = true;
        if (old > 0 && fresh)
        {
            var r = await MsgBox.Show(this, old + (old == 1 ? " item" : " items") + " in the queue failed or were stopped earlier.\n\n" +
                "Try them again as well?\n\nNo: run only the new items (the others stay in the list as they are).", "Start", "Yes", "No", "Cancel");
            if (r == "Cancel" || r == null) return;
            retry = r == "Yes";
        }
        StartQueue(retry);
    }

    void MoveQ(int dir)
    {
        var q = SelectedQ(); if (q == null) return;
        int i = queue.IndexOf(q), j = i + dir;
        if (j < 0 || j >= queue.Count) return;
        queue.RemoveAt(i); queue.Insert(j, q);
        lvQueue.Remove(q.Lvi); lvQueue.Insert(j, q.Lvi); lvQueue.Select(q.Lvi);
        SaveQueue();
    }

    void SaveQueue()
    {
        try
        {
            var arr = queue.Select(q => (object)new Dict { { "job", q.Job }, { "probe", q.Probe }, { "status", q == running ? "Pending" : q.Status }, { "was_running", q == running }, { "output", q.Output }, { "error", q.Error } }).ToArray();
            File.WriteAllText(queuePath, J.Dump(arr), new UTF8Encoding(false));
        }
        catch { }
    }

    void LoadQueue()
    {
        try
        {
            if (!File.Exists(queuePath)) return;
            foreach (var o in J.A(J.Parse(File.ReadAllText(queuePath, Encoding.UTF8))))
            {
                var q = new QItem { Job = J.D(J.G(o, "job")), Probe = J.D(J.G(o, "probe")), Status = J.S(J.G(o, "status")), Output = J.S(J.G(o, "output")), Error = J.S(J.G(o, "error")) };
                if (q.Job == null) continue;
                if (q.Status == "" || q.Status == "Interrupted" || !(q.Status.StartsWith("Done") || q.Status.StartsWith("Error") || q.Status == "Stopped")) q.Status = "Pending";
                if (J.B(J.G(o, "was_running"))) Log("Interrupted last time, will start again: " + QName(q));
                AddQueueItem(q);
            }
        }
        catch (Exception ex) { SetStatus("queue.json could not be read: " + ex.Message); }
    }

    void SetRunningUi(bool on)
    {
        queueActive = on;
        btnStart.IsEnabled = !on && toolsReady; btnStop.IsEnabled = on; btnPause.IsEnabled = on;
        if (!on) { paused = false; btnPause.SetText("Pause"); }
    }

    // Start with a video in the editor: it goes into the queue first (an item being edited is updated
    // with the changes) -- otherwise Start ran only what was queued, and settings just made in the
    // editor ("Use for this video" included) silently didn't apply
    async Task<bool> QueueEditorFirst()
    {
        if (probe == null || queueActive) return true;
        if (editing != null && queue.Contains(editing) && editing != running)
        {
            AddToQueue();                       // updates the queued item
            return probe == null;               // still loaded = BuildJob refused (its message is shown)
        }
        if (editing != null) return true;
        var r = await MsgBox.Show(this, "The video in the editor (" + Path.GetFileName(J.S(J.G(probe, "path"))) + ") isn't in the queue yet.\n\n" +
            "Add it to the queue and start?\n\nNo: start the queue without it.", "Start", "Yes", "No", "Cancel");
        if (r == "Cancel" || r == null) return false;
        if (r == "Yes") { AddToQueue(); return probe == null; }
        return true;
    }

    void StartQueue(bool retry = true)
    {
        if (queueActive) return;
        if (!queue.Any(q => q.Status == "Pending" || q.Status == "Interrupted" || (retry && (q.Status == "Stopped" || q.Status.StartsWith("Error")))))
        { SetStatus("Nothing to do: add something to the queue first."); return; }
        if (retry) foreach (var q in queue.Where(q => q.Status == "Stopped" || q.Status.StartsWith("Error"))) { q.Status = "Pending"; q.Error = ""; RefreshQ(q); }
        stopRequested = false;
        SetRunningUi(true);
        RunNext();
    }

    void RunNext()
    {
        var q = queue.FirstOrDefault(x => x.Status == "Pending" || x.Status == "Interrupted");
        if (q == null || stopRequested)
        {
            running = null; SetRunningUi(false);
            int done = queue.Count(x => x.Status.StartsWith("Done")), bad = queue.Count(x => x.Status.StartsWith("Error"));
            lblStage.Text = stopRequested ? "Stopped" : "Queue finished"; pbStage.IsIndeterminate = false; pbStage.Value = stopRequested ? 0 : 100;
            lblDetail.Text = string.Format("{0} done, {1} failed", done, bad);
            SaveQueue();
            if (!stopRequested) FlashWindow();
            return;
        }
        running = q; q.Status = "Starting"; q.Error = ""; RefreshQ(q); SaveQueue();
        OpenJobLog(QName(q));
        Log("=== " + QName(q) + "   (" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + ")");
        if (jobLog != null) Log("log file: " + jobLog);
        string jf = Path.Combine(Path.GetTempPath(), "moflex_studio_job_" + Guid.NewGuid().ToString("N") + ".json");
        File.WriteAllText(jf, J.Dump(q.Job), new UTF8Encoding(false));
        lblStage.Text = "Starting: " + QName(q); lblDetail.Text = ""; pbStage.IsIndeterminate = false; pbStage.Value = 0;
        jobDuration = 0;
        string lastError = null;
        var p = new Process { StartInfo = Backend.Psi("run", jf), EnableRaisingEvents = true };
        p.OutputDataReceived += (s, e) =>
        {
            if (e.Data == null) return;
            UI(() => { var m = OnEvent(q, e.Data); if (m != null) lastError = m; });
        };
        p.ErrorDataReceived += (s, e) => { if (!string.IsNullOrWhiteSpace(e.Data)) UI(() => LogTool(e.Data)); };
        p.Exited += (s, e) =>
        {
            // drain the redirected output first, so 'done' is handled before the exit
            int code = -1; try { p.WaitForExit(); code = p.ExitCode; } catch { }
            UI(() =>
            {
                try { File.Delete(jf); } catch { }
                proc = null; trackTimer.Stop();
                if (stopRequested) { q.Status = "Stopped"; }
                else if (!q.Status.StartsWith("Done"))
                {
                    if (lastError != null) { q.Status = "Error"; q.Error = lastError; Log("! " + q.Error); }
                    else { q.Status = "Interrupted"; q.Error = ""; Log("! interrupted (the backend was stopped from outside, exit code " + code + "); it will run again on Start"); }
                }
                LogRepeatsSummary();
                Log("=== " + q.Status + "   (" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + ")");
                jobLog = null;
                if (!q.Status.StartsWith("Done")) DeleteWork(currentWork);
                currentWork = "";
                RefreshQ(q); SaveQueue();
                RunNext();
            });
        };
        Native.ResetHidden();
        try { p.Start(); Native.KillWithApp(p); proc = p; p.BeginOutputReadLine(); p.BeginErrorReadLine(); trackTimer.Start(); }
        catch (Exception ex) { q.Status = "Error"; q.Error = ex.Message; RefreshQ(q); Log("! " + ex.Message); jobLog = null; running = null; SetRunningUi(false); }
    }

    static string Clock(double s) { int t = (int)Math.Round(s); return t >= 3600 ? string.Format("{0}:{1:00}:{2:00}", t / 3600, t / 60 % 60, t % 60) : string.Format("{0}:{1:00}", t / 60, t % 60); }

    // one backend event; returns an error message when it is one
    string OnEvent(QItem q, string line)
    {
        object ev;
        try { ev = J.Parse(line); } catch { Log(line); return null; }
        string type = J.S(J.G(ev, "type"));
        switch (type)
        {
            case "start":
                jobDuration = J.F(J.G(ev, "duration"));
                currentWork = J.S(J.G(ev, "work"));
                break;
            case "stage":
                stageStart = DateTime.Now;
                lblStage.Text = string.Format("{0}/{1}  {2}", J.I(J.G(ev, "index")), J.I(J.G(ev, "total")), J.S(J.G(ev, "text")));
                pbStage.IsIndeterminate = false; pbStage.Value = 0; lblDetail.Text = "";
                q.Status = string.Format("{0}/{1} {2}", J.I(J.G(ev, "index")), J.I(J.G(ev, "total")), StageShort(J.S(J.G(ev, "stage"))));
                RefreshQ(q); Log(lblStage.Text);
                break;
            case "progress":
            {
                if (paused) break;
                string st = J.S(J.G(ev, "stage"));
                object pct = J.G(ev, "pct");
                double el = J.F(J.G(ev, "elapsed"));
                if (st == "moflex")
                {
                    // the encoder writes nothing until the end: show elapsed vs a rough estimate (~19x realtime + startup)
                    double est = 20 + jobDuration / 19.0;
                    int v = (int)Math.Min(97, el / Math.Max(1, est) * 100);
                    pbStage.Value = Math.Max(0, v);
                    lblDetail.Text = string.Format("{0}  {1} elapsed, roughly {2} expected", J.S(J.G(ev, "note")), Clock(el), Clock(est));
                    q.Status = "2/3 Encoding " + Clock(el);
                    try { Native.HideEncoderWindows(); } catch { }
                }
                else if (pct != null)
                {
                    double pv = J.F(pct);
                    pbStage.Value = (int)Math.Max(0, Math.Min(100, pv));
                    object eta = J.G(ev, "eta"), sp = J.G(ev, "speed");
                    string note = J.S(J.G(ev, "note"));
                    lblDetail.Text = string.Format(J.CI, "{0:0}%{1}{2}{3}", pv, eta != null ? "  " + Clock(J.F(eta)) + " left" : "",
                        sp != null ? string.Format(J.CI, "  {0:0.0}x", J.F(sp)) : "", note != "" ? "  " + note : "");
                    var parts = q.Status.Split(' ');
                    q.Status = (parts.Length >= 2 ? parts[0] + " " + parts[1] : q.Status) + string.Format(" {0:0}%", pv);
                }
                RefreshQ(q);
                break;
            }
            case "log":
                Log("  " + J.S(J.G(ev, "text")));
                break;
            case "done":
                q.Output = J.S(J.G(ev, "output"));
                q.Status = "Done " + Clock(J.F(J.G(ev, "seconds")));
                pbStage.Value = 100;
                lblDetail.Text = string.Format(J.CI, "{0}  ({1:0.0} MB)", Path.GetFileName(q.Output), J.F(J.G(ev, "size")) / 1048576.0);
                Log("done: " + q.Output);
                var warns = J.A(J.G(ev, "warnings"));
                if (warns.Length > 0)
                {
                    q.Status += " - check log";
                    foreach (var w in warns) Log("! warning: " + J.S(w));
                }
                RefreshQ(q);
                break;
            case "error":
                string m = J.S(J.G(ev, "message"));
                Log("! " + m);
                return m;
        }
        return null;
    }

    static string StageShort(string s) => s == "iw3" ? "2D→3D" : s == "avi" ? "AVI" : s == "moflex" ? "Encoding" : s == "super" ? "Building" : s == "cia" ? "CIA" : s;

    string stageBeforePause = "", statusBeforePause = "";
    void TogglePause()
    {
        if (proc == null || running == null) return;
        if (!paused)
        {
            int n = Native.SetJobSuspended(true);
            if (n == 0) { SetStatus("Nothing to pause right now."); return; }
            paused = true; btnPause.SetText("Resume");
            stageBeforePause = lblStage.Text; statusBeforePause = running.Status; lblStage.Text = "Paused  (" + stageBeforePause + ")";
            running.Status = "Paused"; RefreshQ(running);
            Log("paused");
        }
        else
        {
            Native.SetJobSuspended(false);
            paused = false; btnPause.SetText("Pause");
            lblStage.Text = stageBeforePause; running.Status = statusBeforePause; RefreshQ(running);
            Log("resumed");
        }
    }

    // the job's temp folder (lossless AVI etc.); the backend removes it itself unless it was killed
    void DeleteWork(string dir)
    {
        if (string.IsNullOrEmpty(dir) || !Path.GetFileName(dir).StartsWith("moflex_studio_")) return;
        Task.Run(() =>
        {
            for (int i = 0; i < 20 && Directory.Exists(dir); i++)
            {
                try { Directory.Delete(dir, true); } catch { Thread.Sleep(500); }
            }
            bool gone = !Directory.Exists(dir);
            UI(() => Log(gone ? "removed the job's temp files" : "could not remove " + dir + " (it is cleaned up on the next start)"));
        });
    }

    void StopQueue()
    {
        if (paused) { Native.SetJobSuspended(false); paused = false; btnPause.SetText("Pause"); }
        stopRequested = true;
        btnStop.IsEnabled = false;
        if (proc != null)
        {
            var p = proc;
            lblStage.Text = "Stopping...";
            Task.Run(() => Native.KillJob(p));
        }
        else RunNext();
    }
}
