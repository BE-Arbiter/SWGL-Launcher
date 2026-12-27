using System.IO.Compression;

namespace SWGLLauncher
{
    /// <summary>Un morceau contenu dans une archive .pk3 du mod.</summary>
    /// <param name="Archive">Nom de l'archive, dans le dossier SWGL ("SWGL_Menu.pk3").</param>
    /// <param name="Entry">Chemin du morceau dans l'archive ("music/mp/menu.mp3").</param>
    internal sealed record ModTrack(string Archive, string Entry)
    {
        /// <summary>Valeur memorisee dans launcher.properties.</summary>
        public string Key => $"{Archive}|{Entry}";

        /// <summary>Nom affiche : "Map Alderaan / alderaan.mp3".</summary>
        public string Label
        {
            get
            {
                string source = Path.GetFileNameWithoutExtension(Archive);

                if (source.StartsWith("SWGL_", StringComparison.OrdinalIgnoreCase))
                {
                    source = source["SWGL_".Length..];
                }

                return $"{source.Replace('_', ' ')} / {Entry[ModMusic.EntryPrefix.Length..]}";
            }
        }
    }

    /// <summary>
    /// Musiques du mod installe, lues directement dans ses archives .pk3 (des zip) sans rien
    /// extraire sur le disque.
    /// </summary>
    internal static class ModMusic
    {
        public const string EntryPrefix = "music/";

        private const string ModFolder = "SWGL";

        /// <summary>En dessous, ce sont des ambiances ou des bruitages plutot que des musiques.</summary>
        private const long MinTrackBytes = 500 * 1024;

        private static readonly string[] Extensions = [".mp3", ".wav"];

        /// <summary>Liste les morceaux : menus et missions d'abord, puis les cartes.</summary>
        public static List<ModTrack> List(string installRoot)
        {
            var tracks = new List<ModTrack>();
            string folder = Path.Combine(installRoot, ModFolder);

            if (!Directory.Exists(folder))
            {
                return tracks;
            }

            foreach (string path in Directory.EnumerateFiles(folder, "*.pk3"))
            {
                try
                {
                    using ZipArchive archive = OpenArchive(path);

                    tracks.AddRange(archive.Entries
                        .Where(entry => entry.Length >= MinTrackBytes
                            && entry.FullName.StartsWith(EntryPrefix, StringComparison.OrdinalIgnoreCase)
                            && Extensions.Contains(Path.GetExtension(entry.FullName), StringComparer.OrdinalIgnoreCase))
                        .Select(entry => new ModTrack(Path.GetFileName(path), entry.FullName)));
                }
                catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException)
                {
                    // Archive illisible ou en cours de remplacement : ses morceaux manquent, c'est tout.
                }
            }

            return [.. tracks
                .OrderBy(track => track.Archive.StartsWith("SWGL_Map_", StringComparison.OrdinalIgnoreCase))
                .ThenBy(track => track.Label, StringComparer.OrdinalIgnoreCase)];
        }

        /// <summary>
        /// Charge un morceau en memoire, pour ne pas verrouiller l'archive pendant la lecture :
        /// une mise a jour doit pouvoir la remplacer. Null s'il n'est pas disponible.
        /// </summary>
        public static (Stream Content, string Extension)? Open(string installRoot, string key)
        {
            int separator = key.IndexOf('|');

            if (separator <= 0)
            {
                return null;
            }

            try
            {
                // Nom de fichier seul : la configuration ne designe rien hors du dossier du mod.
                string path = Path.Combine(installRoot, ModFolder, Path.GetFileName(key[..separator]));

                if (!File.Exists(path))
                {
                    return null;
                }

                using ZipArchive archive = OpenArchive(path);
                ZipArchiveEntry? entry = archive.GetEntry(key[(separator + 1)..]);

                if (entry is null)
                {
                    return null;
                }

                var buffer = new MemoryStream((int)entry.Length);

                using (Stream content = entry.Open())
                {
                    content.CopyTo(buffer);
                }

                buffer.Position = 0;
                return (buffer, Path.GetExtension(entry.FullName));
            }
            catch (Exception exception) when (exception is IOException or InvalidDataException
                or UnauthorizedAccessException or ArgumentException)
            {
                return null;
            }
        }

        private static ZipArchive OpenArchive(string path) => new(
            new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete),
            ZipArchiveMode.Read);
    }
}
