using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media.Imaging;

namespace CordShelf
{
    // All callbacks run on the UI dispatcher, including while ShowDialog pumps messages.
    internal sealed class CaptureRouter
    {
        internal const int PairSeconds = 12;
        readonly Line line;
        readonly Func<string, Rect?, Guid> show;
        readonly Func<DateTime> clock;
        sealed class Arrival
        {
            public Guid Id;
            public string Path;
            public bool Clipboard;
            public DateTime At;
        }
        readonly List<Arrival> recent = new List<Arrival>();
        readonly List<KeyValuePair<string, Rect?>> waiting = new List<KeyValuePair<string, Rect?>>();
        readonly List<KeyValuePair<DateTime, Thumbnails.Sample>> protectedImages =
            new List<KeyValuePair<DateTime, Thumbnails.Sample>>();
        // A file can finish writing after the replay window expires. Keep only
        // references to the original fingerprints that apply to that path.
        readonly Dictionary<string, HashSet<Thumbnails.Sample>> pendingChecks =
            new Dictionary<string, HashSet<Thumbnails.Sample>>(StringComparer.OrdinalIgnoreCase);
        readonly HashSet<string> unreadableWhileArmed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        Thumbnails.Sample original;
        bool armed;
        Guid editId;
        bool editing { get { return editId != Guid.Empty; } }

        internal CaptureRouter(Line line, Func<string, Rect?, Guid> show, Func<DateTime> clock = null)
        {
            this.line = line;
            this.show = show;
            this.clock = clock ?? (() => DateTime.UtcNow);
        }

        internal bool Arm()
        {
            if (armed || editing) return false;
            armed = true;
            return true;
        }

        // Hold only paths while the snipping overlay is active. Never pair an
        // editor request with a same-looking screenshot from before Arm().
        internal Guid BeginEdit(BitmapSource image)
        {
            // A modal editor pumps dispatcher messages. A nested delivery must
            // neither replace its fingerprint nor be able to end its session.
            if (editing) return Guid.Empty;
            var id = editId = Guid.NewGuid();
            try
            {
                original = Thumbnails.Sample.Read(image);
                Drain();
                return id;
            }
            catch
            {
                EndEdit(id);
                CancelRequest();
                throw;
            }
        }

        internal Action UnverifiedFiles;
        internal Action SourceLost;

        internal void CancelRequest()
        {
            if (!armed) return;
            if (WithholdPending() && UnverifiedFiles != null) UnverifiedFiles();
        }

        bool WithholdPending()
        {
            armed = false;
            // There was no trustworthy image to match. Keep unknown originals
            // on disk, including files that have not finished writing yet.
            bool withheld = waiting.Count != 0 || unreadableWhileArmed.Count != 0;
            foreach (var entry in waiting) pendingChecks.Remove(entry.Key);
            foreach (var path in unreadableWhileArmed)
                pendingChecks[path] = new HashSet<Thumbnails.Sample> { null };
            waiting.Clear();
            unreadableWhileArmed.Clear();
            return withheld;
        }

        internal void CancelVerified(BitmapSource image)
        {
            // Only the verified, still-current snip can exclude unrelated files.
            if (!armed) return;
            EndEdit(BeginEdit(image));
        }

        internal void RejectReplacement()
        {
            if (!armed) return;
            WithholdPending();
            Expire();
            // No trusted pixels remain. A null reference protects every automatic
            // arrival in the pairing window. Remember() also pins that decision
            // to unfinished files, even when they finish after the window ends.
            protectedImages.Add(new KeyValuePair<DateTime, Thumbnails.Sample>(clock(), null));
            if (SourceLost != null) SourceLost();
        }

        internal void Attach(ClipboardCatcher catcher)
        {
            catcher.IgnoreClipboard = IgnoreClipboard;
            catcher.VerifiedCancellation = CancelVerified;
            catcher.UnverifiedCapture = RejectReplacement;
            catcher.EditorCancelled = CancelRequest;
        }

        internal Action<string> RetryQueued;

        internal void Attach(ScreenshotWatcher watcher)
        {
            RetryQueued = watcher.RetryQueued;
            watcher.NotReady = NotReady;
            watcher.Snapshot = ForgetMissing;
        }

        void Remember(string path)
        {
            if (!editing && protectedImages.Count == 0) return;
            HashSet<Thumbnails.Sample> checks;
            if (!pendingChecks.TryGetValue(path, out checks))
                pendingChecks[path] = checks = new HashSet<Thumbnails.Sample>();
            if (editing) checks.Add(original);
            foreach (var entry in protectedImages) checks.Add(entry.Value);
        }

        void NotReady(string path)
        {
            Expire();
            if (armed) unreadableWhileArmed.Add(path);
            Remember(path);
        }

        void ForgetMissing(HashSet<string> present)
        {
            if (pendingChecks.Count != 0)
                foreach (var path in pendingChecks.Keys.Where(p => !present.Contains(p)).ToArray())
                    pendingChecks.Remove(path);
            if (unreadableWhileArmed.Count != 0) unreadableWhileArmed.IntersectWith(present);
            if (waiting.Count != 0) waiting.RemoveAll(file => !present.Contains(file.Key));
        }

        void Drain()
        {
            armed = false;
            Expire();
            foreach (var path in unreadableWhileArmed) Remember(path);
            unreadableWhileArmed.Clear();
            var pending = waiting.ToArray();
            waiting.Clear();
            foreach (var file in pending)
                if (!Accept(file.Key, file.Value, false) && RetryQueued != null) RetryQueued(file.Key);
        }

        internal void EndEdit(Guid id)
        {
            if (id == Guid.Empty || id != editId) return;
            // Saving or cancelling must not expose a replay of the unmarked
            // clipboard image. Multiple revisions can arrive for one capture.
            Expire();
            protectedImages.Add(new KeyValuePair<DateTime, Thumbnails.Sample>(clock(), original));
            original = null;
            editId = Guid.Empty;
        }

        void Expire()
        {
            var now = clock();
            recent.RemoveAll(r => (now - r.At).TotalSeconds > PairSeconds);
            protectedImages.RemoveAll(r => (now - r.Key).TotalSeconds > PairSeconds);
        }

        bool Protected(Thumbnails.Sample sample)
        {
            // If a decode fails during redaction, err on the side of keeping
            // the file off the line. Never remove the Windows original.
            return sample == null || (editing && (original == null || original.Matches(sample))) ||
                protectedImages.Any(p => p.Value == null || p.Value.Matches(sample));
        }

        internal bool IgnoreClipboard(BitmapSource image)
        {
            Expire();
            return (editing || protectedImages.Count != 0) && Protected(Thumbnails.Sample.Read(image));
        }

        // False means the file should be retried. Intentional suppression is final.
        internal bool Accept(string path, Rect? from, bool clipboard)
        {
            Expire();
            if (clipboard)
            {
                if ((editing || protectedImages.Count != 0) && Protected(Thumbnails.Sample.Read(path))) return true;
                return Deliver(path, from, true);
            }

            Remember(path);
            if (armed)
            {
                waiting.Add(new KeyValuePair<string, Rect?>(path, from));
                return true;
            }

            HashSet<Thumbnails.Sample> checks;
            if (!pendingChecks.TryGetValue(path, out checks)) return Deliver(path, from, false);
            // Failure to read the candidate is retryable. A missing reference
            // fingerprint is different: we cannot safely rule out the original.
            if (!checks.Contains(null))
            {
                var candidate = Thumbnails.Sample.Read(path);
                if (candidate == null) return false;
                if (!checks.Any(candidate.Matches) && !Deliver(path, from, false)) return false;
            }
            pendingChecks.Remove(path);
            return true;
        }

        bool Deliver(string path, Rect? from, bool clipboard)
        {
            // Match the actual card, not merely a file still present on disk.
            // A fresh copy after Take down must remain usable. A late Windows
            // auto-save for a dismissed clipboard card should stay dismissed.
            foreach (var r in recent.ToArray())
            {
                if (r.Clipboard == clipboard) continue;
                var card = line.Find(r.Id);
                bool live = card != null && !card.Falling && card.Kind == CardKind.Picture &&
                    String.Equals(card.Path, r.Path, StringComparison.OrdinalIgnoreCase);
                if (!live && clipboard) { recent.Remove(r); continue; }
                if (!Thumbnails.SamePicture(r.Path, path)) continue;
                recent.Remove(r);
                Trace.Write("paired after " + (int)(clock() - r.At).TotalMilliseconds + " ms");
                // Only a newly generated and never displayed inbox copy may
                // be discarded. Existing cards may still be uploading.
                if (clipboard && live && Line.InInbox(path) &&
                    !line.Items.Any(i => String.Equals(i.Path, path, StringComparison.OrdinalIgnoreCase)))
                {
                    try { File.Delete(path); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
                return true;
            }
            var id = show(path, from);
            if (id != Guid.Empty)
                recent.Add(new Arrival { Id = id, Path = path, Clipboard = clipboard, At = clock() });
            return id != Guid.Empty || line.Items.Any(i => !i.Falling &&
                String.Equals(i.Path, path, StringComparison.OrdinalIgnoreCase));
        }
    }
}
