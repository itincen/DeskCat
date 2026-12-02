using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Xml.Linq;

namespace PocketCat
{
    internal sealed class Cat
    {
        public string Id;
        public string Name;
        public bool Cartoon;
    }

    internal sealed class CatLibrary
    {
        private readonly string folder;
        private string IndexPath { get { return Path.Combine(folder, "library.xml"); } }

        public readonly List<Cat> Cats = new List<Cat>();
        public string ActiveId = "";
        public int Size = 320;
        public bool ClickThrough;
        public bool Suspended;
        public string ImageProvider = "openai";
        public string ImageProtocol = "openai";
        public string ImageEndpoint = "";
        public string ImageModel = "";
        public int? X;
        public int? Y;

        public CatLibrary(string folder)
        {
            this.folder = folder;
            if (!File.Exists(IndexPath))
                return;

            XElement root = XDocument.Load(IndexPath).Root;
            ActiveId = (string)root.Attribute("active") ?? "";
            Size = Math.Max(180, Math.Min(520, (int?)root.Attribute("size") ?? 320));
            ClickThrough = (bool?)root.Attribute("clickThrough") ?? false;
            Suspended = (bool?)root.Attribute("suspended") ?? false;
            X = (int?)root.Attribute("x");
            Y = (int?)root.Attribute("y");
            XElement service = root.Element("imageService");
            if (service != null)
            {
                ImageProvider = (string)service.Attribute("provider") ?? ImageProvider;
                ImageProtocol = (string)service.Attribute("protocol") ?? ImageProtocol;
                ImageEndpoint = (string)service.Attribute("endpoint") ?? "";
                ImageModel = (string)service.Attribute("model") ?? "";
            }
            foreach (XElement item in root.Elements("cat"))
            {
                string id = (string)item.Attribute("id");
                Guid parsed;
                if (!Guid.TryParseExact(id, "N", out parsed) || !File.Exists(OriginalPath(id)) ||
                    Cats.Any(cat => cat.Id == id))
                    continue;
                Cats.Add(new Cat {
                    Id = id,
                    Name = (string)item.Attribute("name") ?? "宠物",
                    Cartoon = (bool?)item.Attribute("cartoon") ?? true
                });
            }
            Cat selected = Active;
            ActiveId = selected == null ? "" : selected.Id;
        }

        public Cat Active { get { return Cats.Find(cat => cat.Id == ActiveId) ?? Cats.FirstOrDefault(); } }

        public Bitmap LoadPicture(Cat cat)
        {
            return LoadOriginal(cat);
        }

        public Bitmap LoadOriginal(Cat cat)
        {
            return cat == null ? null : ReadPicture(OriginalPath(cat.Id));
        }

        public bool HasAnimation(Cat cat)
        {
            return ReadAtlas(cat, delegate(Bitmap atlas) { return true; });
        }

        public Bitmap[] LoadPoses(Cat cat)
        {
            return ReadAtlas<Bitmap[]>(cat, SpriteAtlas.Split);
        }

        public Bitmap LoadPortrait(Cat cat)
        {
            if (cat == null)
                return null;
            return (cat.Cartoon ? ReadAtlas<Bitmap>(cat, SpriteAtlas.Portrait) : null) ?? LoadOriginal(cat);
        }

        private T ReadAtlas<T>(Cat cat, Func<Bitmap, T> read)
        {
            if (cat == null || !Cats.Contains(cat))
                return default(T);

            string path = AnimationPath(cat.Id);
            if (!File.Exists(path))
                return default(T);
            try
            {
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))
                using (var atlas = new Bitmap(stream))
                {
                    if (atlas.Width == SpriteAtlas.NormalizedSize && atlas.Height == SpriteAtlas.NormalizedSize)
                        return read(atlas);
                }
            }
            catch (IOException) { }
            catch (InvalidDataException) { }
            catch (UnauthorizedAccessException) { }
            catch (ArgumentException) { }
            catch (InvalidOperationException) { }
            catch (ExternalException) { }
            catch (OutOfMemoryException) { }
            return default(T);
        }

        public Cat Import(string name, Bitmap picture)
        {
            Directory.CreateDirectory(folder);
            var cat = new Cat { Id = Guid.NewGuid().ToString("N"), Name = name, Cartoon = false };
            string original = OriginalPath(cat.Id);
            string previous = ActiveId;
            try
            {
                WriteAtomically(original, delegate(FileStream stream) { picture.Save(stream, ImageFormat.Png); }, null);
                Cats.Add(cat);
                ActiveId = cat.Id;
                Save();
                return cat;
            }
            catch
            {
                ActiveId = previous;
                Cats.Remove(cat);
                DeleteIfPossible(original);
                throw;
            }
        }

        public void SaveAnimation(Cat cat, Bitmap normalized)
        {
            if (cat == null || !Cats.Contains(cat))
                throw new InvalidOperationException("这只宠物已从宠物库移除，无法保存动作。");
            if (normalized == null)
                throw new ArgumentNullException("normalized");
            if (normalized.Width != SpriteAtlas.NormalizedSize || normalized.Height != SpriteAtlas.NormalizedSize)
                throw new InvalidDataException("动作图集的尺寸无效。请重新生成或导入。");

            string path = AnimationPath(cat.Id);
            string backup = path + ".rollback-" + Guid.NewGuid().ToString("N");
            bool previous = cat.Cartoon;
            bool preserveBackup = false;
            try
            {
                WriteAtomically(path, delegate(FileStream stream) { normalized.Save(stream, ImageFormat.Png); }, backup);
                cat.Cartoon = true;
                try
                {
                    Save();
                }
                catch
                {
                    cat.Cartoon = previous;
                    if (File.Exists(backup))
                    {
                        // Keep the original atlas available for recovery if rollback itself fails.
                        preserveBackup = true;
                        File.Replace(backup, path, null);
                        preserveBackup = false;
                    }
                    else
                        File.Delete(path);
                    throw;
                }
            }
            finally
            {
                if (!preserveBackup)
                    DeleteIfPossible(backup);
            }
        }

        public void Remove(Cat cat)
        {
            if (cat == null)
                return;

            int index = Cats.IndexOf(cat);
            if (index < 0)
                return;
            string previous = ActiveId;
            bool wasActive = Active == cat;
            Cats.RemoveAt(index);
            if (wasActive)
                ActiveId = Cats.Count == 0 ? "" : Cats[Math.Min(index, Cats.Count - 1)].Id;
            try
            {
                Save();
            }
            catch
            {
                Cats.Insert(index, cat);
                ActiveId = previous;
                throw;
            }

            DeleteIfPossible(AnimationPath(cat.Id));
            DeleteIfPossible(Path.Combine(folder, cat.Id + "-cartoon.png"));
            DeleteIfPossible(OriginalPath(cat.Id));
        }

        public void Save()
        {
            Directory.CreateDirectory(folder);
            Cat selected = Active;
            var root = new XElement("cats",
                new XAttribute("active", selected == null ? "" : selected.Id),
                new XAttribute("size", Size),
                new XAttribute("clickThrough", ClickThrough),
                new XAttribute("suspended", Suspended));
            if (X.HasValue && Y.HasValue)
            {
                root.SetAttributeValue("x", X.Value);
                root.SetAttributeValue("y", Y.Value);
            }
            string endpointForDisk = ImageProvider == "custom" &&
                !ImageService.CanRememberCustomEndpoint(ImageProtocol, ImageEndpoint, ImageModel) ? "" : ImageEndpoint;
            root.Add(new XElement("imageService",
                new XAttribute("provider", ImageProvider), new XAttribute("protocol", ImageProtocol),
                new XAttribute("endpoint", endpointForDisk), new XAttribute("model", ImageModel)));
            foreach (Cat cat in Cats)
            {
                root.Add(new XElement("cat",
                    new XAttribute("id", cat.Id),
                    new XAttribute("name", cat.Name),
                    new XAttribute("cartoon", cat.Cartoon)));
            }

            WriteAtomically(IndexPath, delegate(FileStream stream) { new XDocument(root).Save(stream); }, null);
        }

        private static void WriteAtomically(string path, Action<FileStream> write, string backup)
        {
            string temporary = path + ".tmp";
            try
            {
                using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    write(stream);
                    stream.Flush(true);
                }
                if (File.Exists(path))
                    File.Replace(temporary, path, backup);
                else
                    File.Move(temporary, path);
            }
            finally
            {
                DeleteIfPossible(temporary);
            }
        }

        private static Bitmap ReadPicture(string path)
        {
            using (var stream = File.OpenRead(path))
            using (var bitmap = new Bitmap(stream))
                return new Bitmap(bitmap);
        }

        private string OriginalPath(string id) { return Path.Combine(folder, id + ".png"); }
        private string AnimationPath(string id) { return Path.Combine(folder, id + "-poses-v1.png"); }

        private static void DeleteIfPossible(string path)
        {
            try { File.Delete(path); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
