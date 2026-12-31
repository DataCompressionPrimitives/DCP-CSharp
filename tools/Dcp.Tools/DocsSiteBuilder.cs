using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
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
            string siteApi = Path.Combine(site, "api");
            CopyRecursively(apiSource, siteApi);
            CopyRecursively(publicSource, Path.Combine(site, "public"));
            WriteApiIndex(apiSource, siteApi);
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

        private static void WriteApiIndex(string apiSource, string siteApi)
        {
            string tocPath = Path.Combine(apiSource, "toc.json");
            if (!File.Exists(tocPath))
            {
                return;
            }

            using (JsonDocument document = JsonDocument.Parse(File.ReadAllText(tocPath, Utf8NoBom)))
            {
                StringBuilder builder = new StringBuilder();
                builder.Append("<!doctype html>\n<html lang=\"en\">\n<head>\n");
                builder.Append("  <meta charset=\"utf-8\">\n");
                builder.Append("  <meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">\n");
                builder.Append("  <title>API Reference - DCP-CSharp</title>\n");
                builder.Append("  <style>\n");
                builder.Append("    body { font-family: system-ui, -apple-system, Segoe UI, sans-serif; line-height: 1.55; margin: 0; color: #1f2328; background: #fff; }\n");
                builder.Append("    header { background: #102a43; color: #fff; padding: 0.75rem 1.25rem; }\n");
                builder.Append("    header a { color: #fff; margin-right: 1rem; text-decoration: none; }\n");
                builder.Append("    header a:hover { text-decoration: underline; }\n");
                builder.Append("    main { max-width: 1040px; margin: 0 auto; padding: 1.25rem; }\n");
                builder.Append("    h1 { margin-top: 0.25rem; }\n");
                builder.Append("    section { border: 1px solid #d0d7de; border-radius: 8px; padding: 0.85rem 1rem; margin: 1rem 0; }\n");
                builder.Append("    h2 { margin: 0 0 0.5rem; font-size: 1.15rem; }\n");
                builder.Append("    ul.types { list-style: none; padding: 0; margin: 0; display: grid; grid-template-columns: repeat(auto-fill, minmax(230px, 1fr)); gap: 0.35rem 1rem; }\n");
                builder.Append("    ul.types li { padding: 0.15rem 0; }\n");
                builder.Append("    a { color: #0969da; }\n");
                builder.Append("    .kind { color: #57606a; font-size: 0.82rem; margin-left: 0.35rem; }\n");
                builder.Append("    footer { max-width: 1040px; margin: 0 auto; padding: 1rem 1.25rem; color: #57606a; font-size: 0.9rem; }\n");
                builder.Append("  </style>\n</head>\n<body>\n");
                builder.Append("  <header>\n");
                builder.Append("    <a href=\"../index.html\"><strong>DCP-CSharp</strong></a>\n");
                builder.Append("    <a href=\"../develop.html\">Developing</a>\n");
                builder.Append("    <a href=\"../implementations.html\">Implementations</a>\n");
                builder.Append("    <a href=\"../examples.html\">Examples</a>\n");
                builder.Append("    <a href=\"../changelog.html\">Changelog</a>\n");
                builder.Append("    <a href=\"index.html\">API Reference</a>\n");
                builder.Append("    <a href=\"../license.html\">License</a>\n");
                builder.Append("  </header>\n  <main>\n");
                builder.Append("    <h1>DCP-CSharp API Reference</h1>\n");
                builder.Append("    <p>Browse the public namespaces, types and members generated from the C# XML documentation.</p>\n");

                JsonElement root = document.RootElement;
                JsonElement items;
                if (root.TryGetProperty("items", out items) && items.ValueKind == JsonValueKind.Array)
                {
                    foreach (JsonElement namespaceItem in items.EnumerateArray())
                    {
                        string namespaceName = GetString(namespaceItem, "name");
                        string namespaceHref = GetString(namespaceItem, "href");
                        builder.Append("    <section>\n      <h2><a href=\"").Append(EscapeAttribute(namespaceHref)).Append("\">")
                            .Append(EscapeHtml(namespaceName)).Append("</a></h2>\n");
                        JsonElement typeItems;
                        if (namespaceItem.TryGetProperty("items", out typeItems) && typeItems.ValueKind == JsonValueKind.Array)
                        {
                            builder.Append("      <ul class=\"types\">\n");
                            foreach (JsonElement typeItem in typeItems.EnumerateArray())
                            {
                                string typeName = GetString(typeItem, "name");
                                string typeHref = GetString(typeItem, "href");
                                string kind = GetString(typeItem, "type");
                                builder.Append("        <li><a href=\"").Append(EscapeAttribute(typeHref)).Append("\">")
                                    .Append(EscapeHtml(typeName)).Append("</a><span class=\"kind\">")
                                    .Append(EscapeHtml(kind)).Append("</span></li>\n");
                            }

                            builder.Append("      </ul>\n");
                        }

                        builder.Append("    </section>\n");
                    }
                }

                builder.Append("  </main>\n  <footer>Data Compression Primitives for C# and .NET. MIT licensed.</footer>\n</body>\n</html>\n");
                File.WriteAllText(Path.Combine(siteApi, "index.html"), builder.ToString(), Utf8NoBom);
            }
        }

        private static string GetString(JsonElement element, string propertyName)
        {
            JsonElement value;
            return element.TryGetProperty(propertyName, out value) && value.ValueKind == JsonValueKind.String
                ? value.GetString()
                : string.Empty;
        }

        private static string EscapeHtml(string value)
        {
            return value.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
        }

        private static string EscapeAttribute(string value)
        {
            return EscapeHtml(value).Replace("\"", "&quot;");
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
                + "    <a href=\"{{ '/api/index.html' | relative_url }}\">API Reference</a>\n"
                + "    <a href=\"{{ '/license.html' | relative_url }}\">License</a>\n"
                + "  </header>\n"
                + "  <main>{{ content }}</main>\n"
                + "  <footer>Data Compression Primitives for C# and .NET. MIT licensed.</footer>\n"
                + "</body>\n"
                + "</html>\n";
        }
    }
}
