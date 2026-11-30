using System;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text.RegularExpressions;

namespace ChickenInvader
{
    [DataContract]
    internal sealed class SaveData
    {
        internal const int CurrentVersion = 1;

        [DataMember(IsRequired = true)] public int version = CurrentVersion;
        [DataMember(IsRequired = true)] public int levelIndex;
        [DataMember(IsRequired = true)] public int roundIndex;
        [DataMember(IsRequired = true)] public int score;
        [DataMember(IsRequired = true)] public int lives;
        [DataMember(IsRequired = true)] public int bombs;
        [DataMember(IsRequired = true)] public int weaponPower;
        [DataMember(IsRequired = true)] public int foodProgress;

        internal bool HasValidValues(int foodThreshold) =>
            version == CurrentVersion && levelIndex >= 0 && roundIndex >= 0 &&
            score >= 0 && lives >= 1 && lives <= 3 && bombs >= 0 &&
            weaponPower >= 1 && weaponPower <= 3 && foodProgress >= 0 && foodProgress < foodThreshold;
    }

    internal sealed class SaveSystem
    {
        // The save format is one flat object of integer fields. The serializer alone accepts trailing JSON.
        private const string IntegerField = @"""[a-zA-Z][a-zA-Z0-9]*""[ \t\r\n]*:[ \t\r\n]*-?(?:0|[1-9][0-9]*)";
        private static readonly Regex IntegerObject = new Regex(
            @"\A[ \t\r\n]*\{[ \t\r\n]*" + IntegerField +
            @"(?:[ \t\r\n]*,[ \t\r\n]*" + IntegerField + @")*[ \t\r\n]*\}[ \t\r\n]*\z");
        private readonly DataContractJsonSerializer json = new DataContractJsonSerializer(typeof(SaveData));
        internal string SavePath { get; }

        internal SaveSystem(string directory) => SavePath = Path.Combine(directory, "savegame.json");

        internal bool TryRead(out SaveData data, out string error)
        {
            data = null;
            error = null;
            try
            {
                using var stream = File.OpenRead(SavePath);
                if (stream.Length > 16384) throw new SerializationException("Checkpoint file is too large.");
                using var reader = new StreamReader(stream);
                if (!IntegerObject.IsMatch(reader.ReadToEnd()))
                    throw new SerializationException("Expected one JSON checkpoint object with integer fields.");
                stream.Position = 0;
                data = (SaveData)json.ReadObject(stream);
                return true;
            }
            catch (FileNotFoundException) { return false; }
            catch (DirectoryNotFoundException) { return false; }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException ||
                ex is SerializationException || ex is System.Xml.XmlException)
            {
                error = ex.Message;
                return false;
            }
        }

        internal void Write(SaveData data)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SavePath));
            string temporaryPath = SavePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var stream = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    json.WriteObject(stream, data);
                    stream.Flush(flushToDisk: true);
                }
                // Keep the previous checkpoint intact until the new file is completely written.
                if (File.Exists(SavePath)) File.Replace(temporaryPath, SavePath, null);
                else File.Move(temporaryPath, SavePath);
            }
            finally
            {
                try { File.Delete(temporaryPath); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        internal void Clear() => File.Delete(SavePath);
    }
}
