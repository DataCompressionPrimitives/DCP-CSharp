using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace Dcp.Tools
{
    /// <summary>Assembles the static GitHub Pages site from DocFX API output and project Markdown documents.</summary>
    internal static class DocsSiteBuilder
    {
        private const string Repository = "https://github.com/DataCompressionPrimitives/DCP-CSharp";
        private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);

        private sealed class Page
        {
            public Page(string source, string destination, string title)
            {
                Source = source;
                Destination = destination;
                Title = title;
            }

            public string Source { get; }

            public string Destination { get; }

            public string Title { get; }
        }

        private static readonly Page[] Pages =
        {
            new Page("README.md", "index.md", "DCP-CSharp"),
            new Page("DEVELOP.md", "develop.md", "Developing DCP-CSharp"),
            new Page("IMPLEMENTATIONS.md", "implementations.md", "Implementations"),
            new Page("examples/README.md", "examples.md", "Examples"),
            new Page("CHANGELOG.md", "changelog.md", "Changelog"),
            new Page("LICENSE.md", "license.md", "License")
        };

        public static int Run(string[] args)
        {
            if (args.Length != 3)
            {
                throw new ArgumentException("Usage: docs <docfx-output-directory> <site-directory>");
            }

            string root = Directory.GetCurrentDirectory();
            string docfxOutput = Path.GetFullPath(args[1]);
            string site = Path.GetFullPath(args[2]);
            string apiSource = Path.Combine(docfxOutput, "api");
            string publicSource = Path.Combine(docfxOutput, "public");
            if (!Directory.Exists(apiSource))
            {
                throw new DirectoryNotFoundException("Missing DocFX API directory: " + apiSource);
            }

            if (!Directory.Exists(publicSource))
            {
                throw new DirectoryNotFoundException("Missing DocFX public assets directory: " + publicSource);
            }

            DeleteRecursively(site);
            Directory.CreateDirectory(site);
            CopyRecursively(apiSource, Path.Combine(site, "api"));
            CopyRecursively(publicSource, Path.Combine(site, "public"));
            CopyIfExists(Path.Combine(docfxOutput, "favicon.ico"), Path.Combine(site, "favicon.ico"));
            CopyIfExists(Path.Combine(docfxOutput, "logo.svg"), Path.Combine(site, "logo.svg"));

            foreach (Page page in Pages)
            {
                string source = Path.Combine(root, page.Source);
                if (!File.Exists(source))
                {
                    throw new FileNotFoundException("Missing documentation source: " + page.Source, source);
                }

                string content = File.ReadAllText(source, Utf8NoBom);
                string frontMatter = "---\nlayout: default\ntitle: " + page.Title + "\n---\n";
                File.WriteAllText(Path.Combine(site, page.Destination), frontMatter + RewriteLinks(content, page.Source), Utf8NoBom);
            }

            File.WriteAllText(
                Path.Combine(site, "_config.yml"),
                "title: DCP-CSharp documentation\nbaseurl: /DCP-CSharp\nmarkdown: kramdown\n",
                Utf8NoBom);
            string layouts = Path.Combine(site, "_layouts");
            Directory.CreateDirectory(layouts);
            File.WriteAllText(Path.Combine(layouts, "default.html"), LayoutHtml(), Utf8NoBom);
            Console.WriteLine("Assembled GitHub Pages site in " + site);
            return 0;
        }

        private static string RewriteLinks(string text, string source)
        {
            Regex pattern = new Regex("(!?\\[(?:[^\\[\\]]|\\[[^\\[\\]]*\\])*\\]\\()([^)]+)(\\))");
            return pattern.Replace(text, delegate (Match match)
            {
                return match.Groups[1].Value + MapLink(match.Groups[2].Value, source) + match.Groups[3].Value;
            });
        }

        private static string MapLink(string target, string source)
        {
            string path = target;
            string anchor = string.Empty;
            int hash = path.IndexOf('#');
            if (hash >= 0)
            {
                anchor = path.Substring(hash);
                path = path.Substring(0, hash);
            }

            if (path.Length == 0
                || path.StartsWith("http://", StringComparison.Ordinal)
                || path.StartsWith("https://", StringComparison.Ordinal)
                || path.StartsWith("mailto:", StringComparison.Ordinal)
                || path.StartsWith("api/", StringComparison.Ordinal))
            {
                return path + anchor;
            }

            int sourceSlash = source.LastIndexOf('/');
            string baseDirectory = sourceSlash < 0 ? string.Empty : source.Substring(0, sourceSlash + 1);
            string normalized = NormalizePath(baseDirectory + path);
            if (normalized == "README.md" || normalized == "index.md")
            {
                return "index.html" + anchor;
            }

            if (normalized == "examples" || normalized == "examples/")
            {
                return "examples.html" + anchor;
            }

            foreach (Page page in Pages)
            {
                if (normalized == page.Source)
                {
                    return page.Destination.Substring(0, page.Destination.Length - 3) + ".html" + anchor;
                }
            }

            if (normalized.StartsWith("examples/", StringComparison.Ordinal))
            {
                return Repository + "/tree/main/" + StripTrailingSlash(normalized) + anchor;
            }

            return Repository + "/blob/main/" + normalized + anchor;
        }

        private static string NormalizePath(string path)
        {
            try
            {
                string[] parts = path.Replace('\\', '/').Split('/');
                List<string> stack = new List<string>();
                for (int index = 0; index < parts.Length; index++)
                {
                    string part = parts[index];
                    if (part.Length == 0 || part == ".")
                    {
                        continue;
                    }

                    if (part == ".." && stack.Count > 0)
                    {
                        stack.RemoveAt(stack.Count - 1);
                    }
                    else
                    {
                        stack.Add(part);
                    }
                }

                return string.Join("/", stack.ToArray());
            }
            catch (Exception)
            {
                return path;
            }
        }

        private static string StripTrailingSlash(string path)
        {
            return path.EndsWith("/", StringComparison.Ordinal) ? path.Substring(0, path.Length - 1) : path;
        }

        private static void DeleteRecursively(string path)
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, true);
            }
        }

        private static void CopyIfExists(string source, string destination)
        {
            if (File.Exists(source))
            {
                File.Copy(source, destination, true);
            }
        }

        private static void CopyRecursively(string source, string destination)
        {
            Directory.CreateDirectory(destination);
            foreach (string directory in Directory.GetDirectories(source, "*", SearchOption.AllDirectories))
            {
                Directory.CreateDirectory(directory.Replace(source, destination));
            }

            foreach (string file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
            {
                string target = file.Replace(source, destination);
                string targetDirectory = Path.GetDirectoryName(target);
                if (!string.IsNullOrEmpty(targetDirectory))
                {
                    Directory.CreateDirectory(targetDirectory);
                }

                File.Copy(file, target, true);
            }
        }

        private static string LayoutHtml()
        {
            return "<!doctype html>\n"
                + "<html lang=\"en\">\n"
                + "<head>\n"
                + "  <meta charset=\"utf-8\">\n"
                + "  <meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">\n"
                + "  <title>{{ page.title | default: site.title }}</title>\n"
                + "  <style>\n"
                + "    :root { color-scheme: light dark; }\n"
                + "    body { font-family: system-ui, -apple-system, Segoe UI, sans-serif; line-height: 1.55; margin: 0; color: #1f2328; background: #fff; }\n"
                + "    header { background: #102a43; color: #fff; padding: 0.75rem 1.25rem; }\n"
                + "    header a { color: #fff; margin-right: 1rem; text-decoration: none; }\n"
                + "    header a:hover { text-decoration: underline; }\n"
                + "    main { max-width: 1040px; margin: 0 auto; padding: 1.25rem; }\n"
                + "    pre { background: #f6f8fa; padding: 0.75rem; overflow: auto; border-radius: 6px; }\n"
                + "    code { background: #f6f8fa; padding: 0.1rem 0.25rem; border-radius: 4px; }\n"
                + "    table { border-collapse: collapse; }\n"
                + "    th, td { border: 1px solid #d0d7de; padding: 0.35rem 0.6rem; text-align: left; }\n"
                + "    footer { max-width: 1040px; margin: 0 auto; padding: 1rem 1.25rem; color: #57606a; font-size: 0.9rem; }\n"
                + "  </style>\n"
                + "</head>\n"
                + "<body>\n"
                + "  <header>\n"
                + "    <a href=\"{{ '/' | relative_url }}\"><strong>DCP-CSharp</strong></a>\n"
                + "    <a href=\"{{ '/develop.html' | relative_url }}\">Developing</a>\n"
                + "    <a href=\"{{ '/implementations.html' | relative_url }}\">Implementations</a>\n"
                + "    <a href=\"{{ '/examples.html' | relative_url }}\">Examples</a>\n"
                + "    <a href=\"{{ '/changelog.html' | relative_url }}\">Changelog</a>\n"
                + "    <a href=\"{{ '/api/toc.html' | relative_url }}\">API Reference</a>\n"
                + "    <a href=\"{{ '/license.html' | relative_url }}\">License</a>\n"
                + "  </header>\n"
                + "  <main>{{ content }}</main>\n"
                + "  <footer>Data Compression Primitives for C# and .NET. MIT licensed.</footer>\n"
                + "</body>\n"
                + "</html>\n";
        }
    }
}
