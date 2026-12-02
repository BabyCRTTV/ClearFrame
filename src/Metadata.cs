using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace ClearFrame
{
    internal enum CameraMode { Remove, Keep, Placeholder }

    internal sealed class Metadata
    {
        internal readonly Dictionary<string, object> Fields;
        internal readonly List<string> Groups = new List<string>();
        internal readonly string Mime;
        internal readonly string Hash;
        internal readonly int TextChunks;

        internal Metadata(Dictionary<string, object> fields, string path)
        {
            Fields = fields;
            Mime = Value("File:MIMEType");
            Hash = Value("File:ImageDataHash");
            if (!Engine.Formats.Contains(Mime))
                throw new InvalidDataException("Choose a JPEG, PNG, WebP, AVIF or HEIC image.");
            if (Mime == "image/png" || Mime == "image/apng") TextChunks = PngText.Process(path, null);
            foreach (var group in new[] { "JUMBF", "XMP", "EXIF", "IPTC", "Photoshop" })
                if (HasGroup(group)) Groups.Add(group == "JUMBF" ? "C2PA / JUMBF" : group);
            if (TextChunks != 0) Groups.Add("PNG text");
            if (Fields.Keys.Any(k => k.EndsWith(":Comment"))) Groups.Add("Comment");
            if (Fields.Keys.Any(k => k.StartsWith("QuickTime:Keys:") || k.StartsWith("QuickTime:ItemList:"))) Groups.Add("Media tags");
        }

        internal bool HasGroup(string group) { return Fields.Keys.Any(k => k.StartsWith(group + ":")); }
        internal string Value(string name) { return Fields.ContainsKey(name) ? Convert.ToString(Fields[name], System.Globalization.CultureInfo.InvariantCulture) : ""; }
        internal string Summary { get { return Groups.Count == 0 ? "No target metadata found" : string.Join(", ", Groups); } }
        internal string Orientation
        {
            get
            {
                foreach (string tag in new[] { "EXIF:IFD0:Orientation", "XMP:XMP-tiff:Orientation" })
                    if (Value(tag) != "") return Value(tag);
                return "1";
            }
        }
    }

    internal sealed class Engine
    {
        internal static readonly string[] Formats = { "image/jpeg", "image/png", "image/apng", "image/webp", "image/heic", "image/heif", "image/avif" };
        readonly string tool;
        internal Engine(string executable) { tool = executable; }

        string Run(IEnumerable<string> arguments)
        {
            var info = new ProcessStartInfo(tool, "-config \"\" -charset filename=UTF8 -@ -")
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true,
                RedirectStandardOutput = true, RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8,
                WorkingDirectory = Path.GetDirectoryName(tool)
            };
            // Disable externally configured Perl modules and ExifTool startup configuration.
            foreach (string key in new[] { "PERL5OPT", "PERL5LIB", "PERLLIB", "EXIFTOOL_HOME" })
                info.EnvironmentVariables.Remove(key);
            string[] lines = arguments.ToArray();
            if (lines.Any(s => s.IndexOfAny(new[] { '\r', '\n' }) >= 0))
                throw new InvalidDataException("This filename contains a line break.");
            using (var process = Process.Start(info))
            {
                var stdout = process.StandardOutput.ReadToEndAsync();
                var stderr = process.StandardError.ReadToEndAsync();
                using (var input = new StreamWriter(process.StandardInput.BaseStream, new UTF8Encoding(false)))
                {
                    input.NewLine = "\n";
                    foreach (var arg in lines) input.WriteLine(arg);
                }
                if (!process.WaitForExit(180000))
                {
                    process.Kill();
                    process.WaitForExit();
                    throw new IOException("Inspection or cleaning timed out.");
                }
                Task.WaitAll(stdout, stderr);
                string error = stderr.Result.Trim();
                if (process.ExitCode != 0 || error.Length != 0)
                    throw new IOException(error.Length != 0 ? error : "The metadata engine could not read this image.");
                return stdout.Result;
            }
        }

        internal Metadata Inspect(string path)
        {
            string json = Run(new[] { "-j", "-G0:1", "-a", "-s", "-n", "-api", "ImageHashType=SHA256", "-api", "LimitLongValues=256",
                "-FileType", "-MIMEType", "-ImageDataHash", "-Warning", "-Error", "-EXIF:all", "-XMP:all", "-JUMBF:all",
                "-IPTC:all", "-Photoshop:all", "-MPF:all", "-Keys:all", "-ItemList:all", "-Comment", path });
            var data = new JavaScriptSerializer().Deserialize<List<Dictionary<string,object>>>(json)[0];
            foreach (var kv in data)
                if (kv.Key.EndsWith(":Error") || kv.Key.EndsWith(":Warning"))
                    throw new InvalidDataException(Convert.ToString(kv.Value));
            return new Metadata(data, path);
        }

        internal string Clean(string source, string folder, CameraMode mode)
        {
            string ext = Path.GetExtension(source);
            string temp = Path.Combine(folder, ".clearframe-" + Guid.NewGuid().ToString("N") + ext);
            string scrubbed = temp + ".tmp";
            try
            {
                File.Copy(source, temp, false);
                File.SetAttributes(temp, FileAttributes.Normal);
                Metadata before = Inspect(temp);
                if (before.Hash.Length != 64) throw new InvalidDataException("This image layout does not support lossless verification.");
                if (before.HasGroup("MPF") || before.Fields.Keys.Any(k => k.IndexOf("GainMap", StringComparison.OrdinalIgnoreCase) >= 0 || k.StartsWith("XMP:XMP-GContainer:")))
                    throw new InvalidDataException("This image has linked pictures or an HDR gain map. Its metadata must stay attached.");
                var args = new List<string> { "-overwrite_original", "-XMP:all=", "-JUMBF:all=", "-IPTC:all=", "-Photoshop:all=", "-Comment=", "-Keys:all=", "-ItemList:all=" };
                if (mode != CameraMode.Keep) args.Add("-EXIF:all=");
                // Some editors record page orientation only in XMP. Preserve its display effect.
                if (before.Orientation != "1")
                    args.Add("-IFD0:Orientation#=" + before.Orientation);
                if (mode != CameraMode.Keep)
                    foreach (var tag in new[] { "EXIF:ExifIFD:ColorSpace", "EXIF:IFD0:XResolution", "EXIF:IFD0:YResolution", "EXIF:IFD0:ResolutionUnit", "EXIF:IFD0:YCbCrPositioning", "EXIF:IFD0:WhitePoint", "EXIF:IFD0:PrimaryChromaticities", "EXIF:IFD0:ReferenceBlackWhite", "EXIF:InteropIFD:InteropIndex" })
                        if (before.Value(tag) != "") args.Add("-" + tag.Substring(5) + "#=" + before.Value(tag));
                if (mode == CameraMode.Placeholder && before.Mime == "image/jpeg")
                {
                    args.Add("-IFD0:Make=Placeholder");
                    args.Add("-IFD0:Model=Generic Camera");
                }
                args.Add(temp);
                Run(args);
                if ((before.Mime == "image/png" || before.Mime == "image/apng") && PngText.Process(temp, null) > 0)
                {
                    using (var dest = new FileStream(scrubbed, FileMode.CreateNew, FileAccess.Write))
                        PngText.Process(temp, dest);
                    File.Delete(temp);
                    File.Move(scrubbed, temp);
                }
                Metadata after = Inspect(temp);
                if (after.Hash != before.Hash || after.Mime != before.Mime || after.Orientation != before.Orientation)
                    throw new InvalidDataException("Image data or orientation changed during verification.");
                if (after.Groups.Any(g => g != "EXIF"))
                    throw new InvalidDataException("Metadata remains after cleaning: " + after.Summary);
                if (mode != CameraMode.Keep && after.Fields.Keys.Any(k => k.StartsWith("EXIF:GPS:") || k.EndsWith(":Artist") || k.EndsWith(":UserComment")))
                    throw new InvalidDataException("Private EXIF fields remain after cleaning.");
                string stem = Path.GetFileNameWithoutExtension(source) + "-clean";
                for (int i = 1; ; i++)
                {
                    string target = Path.Combine(folder, stem + (i == 1 ? "" : "-" + i) + ext);
                    try { File.Move(temp, target); return target; }
                    catch (IOException) { if (!File.Exists(target)) throw; }
                }
            }
            finally { File.Delete(temp); File.Delete(scrubbed); }
        }
    }

    // Remove arbitrary PNG text keys, including application-specific prompt and workflow chunks.
    // All non-text chunks, their CRCs and their ordering are copied verbatim.
    internal static class PngText
    {
        internal static int Process(string path, Stream output)
        {
            using (var input = File.OpenRead(path))
            using (var reader = new BinaryReader(input))
            {
                byte[] signature = reader.ReadBytes(8);
                if (!signature.SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }))
                    throw new InvalidDataException("Invalid PNG signature.");
                if (output != null) output.Write(signature, 0, 8);
                int count = 0;
                byte[] buffer = new byte[65536];
                while (input.Position < input.Length)
                {
                    byte[] head = reader.ReadBytes(8);
                    if (head.Length != 8) throw new EndOfStreamException();
                    long size = (((long)head[0] << 24) | ((long)head[1] << 16) | ((long)head[2] << 8) | head[3]) + 4;
                    string kind = Encoding.ASCII.GetString(head, 4, 4);
                    if (size > input.Length - input.Position) throw new InvalidDataException("Incomplete PNG chunk.");
                    bool text = kind == "tEXt" || kind == "iTXt" || kind == "zTXt";
                    if (text) count++;
                    if (output == null || text) input.Seek(size, SeekOrigin.Current);
                    else
                    {
                        output.Write(head, 0, head.Length);
                        while (size > 0)
                        {
                            int n = input.Read(buffer, 0, (int)Math.Min(size, buffer.Length));
                            if (n == 0) throw new EndOfStreamException();
                            output.Write(buffer, 0, n);
                            size -= n;
                        }
                    }
                    if (kind == "IEND")
                    {
                        if (input.Position != input.Length) throw new InvalidDataException("Unexpected data follows the PNG image.");
                        return count;
                    }
                }
                throw new InvalidDataException("Missing PNG end marker.");
            }
        }
    }
}
