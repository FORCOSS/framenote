using System;
using System.Globalization;
using System.Linq;
using System.Text;
using UnityEngine;

namespace Forcoss.FrameNote
{
    internal static class FeedbackCategories
    {
        public static readonly string[] All = { "None", "Bug", "Visual", "Feel", "Audio", "Idea" };

        public static string Normalize(string category)
        {
            if (string.IsNullOrWhiteSpace(category))
                return "";
            string trimmed = category.Trim();
            if (string.Equals(trimmed, "None", StringComparison.OrdinalIgnoreCase))
                return "";
            foreach (string known in All)
            {
                if (string.Equals(trimmed, known, StringComparison.OrdinalIgnoreCase))
                    return known;
            }
            return trimmed;
        }
    }

    internal static class SessionReport
    {
        public static string ToHtml(FeedbackIndex index)
        {
            index ??= new FeedbackIndex { session = "", notes = Array.Empty<FeedbackNote>() };
            var notes = index.notes ?? Array.Empty<FeedbackNote>();

            string firstUnity = notes.Select(n => n?.unityVersion).FirstOrDefault(v => !string.IsNullOrEmpty(v)) ?? "";
            string firstGame = notes.Select(n => n?.gameVersion).FirstOrDefault(v => !string.IsNullOrEmpty(v)) ?? "";

            var cards = new StringBuilder();
            var categoriesInUse = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var note in notes)
            {
                if (note == null)
                    continue;
                string category = FeedbackCategories.Normalize(note.category);
                if (!string.IsNullOrEmpty(category))
                    categoriesInUse.Add(category);

                string numberText = note.number.ToString("D3", CultureInfo.InvariantCulture);
                string scene = string.IsNullOrEmpty(note.scene) ? "Untitled scene" : note.scene;
                string timeClock = FormatClock(note.playSeconds);
                string logsText = note.recentLogs != null ? string.Join(" ", note.recentLogs) : "";
                string searchBlob = string.Join(" ",
                    numberText,
                    category,
                    scene,
                    note.scenePath ?? "",
                    note.text ?? "",
                    note.cameraPosition ?? "",
                    note.cameraRotation ?? "",
                    logsText).ToLowerInvariant();

                cards.Append("<article class=\"card\" data-category=\"")
                    .Append(EscapeHtml(category))
                    .Append("\" data-search=\"")
                    .Append(EscapeHtml(searchBlob))
                    .Append("\">\n");

                cards.Append("  <div class=\"card-head\">\n");
                cards.Append("    <div class=\"card-title\">\n");
                cards.Append("      <span class=\"num\">#").Append(EscapeHtml(numberText)).Append("</span>\n");
                if (!string.IsNullOrEmpty(category))
                {
                    cards.Append("      <span class=\"badge badge-").Append(EscapeHtml(category.ToLowerInvariant())).Append("\">")
                        .Append(EscapeHtml(category)).Append("</span>\n");
                }
                cards.Append("      <span class=\"scene\">").Append(EscapeHtml(scene)).Append("</span>\n");
                cards.Append("    </div>\n");
                cards.Append("    <div class=\"meta-row\">\n");
                cards.Append("      <span>").Append(EscapeHtml(timeClock)).Append("</span>\n");
                cards.Append("      <span>Frame ").Append(note.frame.ToString("N0", CultureInfo.InvariantCulture)).Append("</span>\n");
                if (note.width > 0 && note.height > 0)
                    cards.Append("      <span>").Append(note.width).Append(" &times; ").Append(note.height).Append("</span>\n");
                if (!string.IsNullOrEmpty(note.capturedUtc))
                    cards.Append("      <span class=\"utc\">").Append(EscapeHtml(note.capturedUtc)).Append("</span>\n");
                cards.Append("    </div>\n");
                cards.Append("  </div>\n");

                cards.Append("  <div class=\"card-body\">\n");
                if (!string.IsNullOrEmpty(note.screenshot))
                {
                    string shot = EscapeHtml(note.screenshot);
                    cards.Append("    <div class=\"media\">\n");
                    cards.Append("      <button type=\"button\" class=\"shot-btn\" data-shot=\"").Append(shot)
                        .Append("\" data-caption=\"Note #").Append(EscapeHtml(numberText)).Append(" &middot; ")
                        .Append(EscapeHtml(scene)).Append("\" aria-label=\"Zoom screenshot for note ")
                        .Append(EscapeHtml(numberText)).Append("\">\n");
                    cards.Append("        <img src=\"").Append(shot).Append("\" alt=\"Note ").Append(EscapeHtml(numberText))
                        .Append(" screenshot\" loading=\"lazy\">\n");
                    cards.Append("        <span class=\"zoom-hint\">Click to zoom</span>\n");
                    cards.Append("      </button>\n");

                    if (!string.IsNullOrEmpty(note.video))
                    {
                        string video = EscapeHtml(note.video);
                        cards.Append("      <div class=\"clip-wrap\"><video controls preload=\"metadata\"");
                        if (!string.IsNullOrEmpty(note.screenshot))
                            cards.Append(" poster=\"").Append(shot).Append("\"");
                        cards.Append(" src=\"").Append(video).Append("\"></video></div>\n");
                    }

                    if (!string.IsNullOrEmpty(note.voice))
                    {
                        string voice = EscapeHtml(note.voice);
                        cards.Append("      <div class=\"audio-wrap\"><audio controls preload=\"metadata\" src=\"")
                            .Append(voice).Append("\"></audio><span class=\"audio-len\">")
                            .Append(EscapeHtml(FormatClock(note.voiceSeconds))).Append("</span></div>\n");
                    }
                    cards.Append("    </div>\n");
                }

                cards.Append("    <div class=\"details\">\n");
                if (string.IsNullOrWhiteSpace(note.text))
                    cards.Append("      <p class=\"note-text empty\">No written note.</p>\n");
                else
                    cards.Append("      <p class=\"note-text\">").Append(EscapeHtml(note.text)).Append("</p>\n");

                if (!string.IsNullOrEmpty(note.scenePath) || !string.IsNullOrEmpty(note.cameraPosition) || !string.IsNullOrEmpty(note.cameraRotation))
                {
                    cards.Append("      <dl class=\"kv\">\n");
                    if (!string.IsNullOrEmpty(note.scenePath))
                        cards.Append("        <div><dt>Scene</dt><dd>").Append(EscapeHtml(note.scenePath)).Append("</dd></div>\n");
                    if (!string.IsNullOrEmpty(note.cameraPosition))
                        cards.Append("        <div><dt>Camera pos</dt><dd>").Append(EscapeHtml(note.cameraPosition)).Append("</dd></div>\n");
                    if (!string.IsNullOrEmpty(note.cameraRotation))
                        cards.Append("        <div><dt>Camera rot</dt><dd>").Append(EscapeHtml(note.cameraRotation)).Append("</dd></div>\n");
                    cards.Append("      </dl>\n");
                }

                if (note.recentLogs != null && note.recentLogs.Length > 0)
                {
                    cards.Append("      <details class=\"logs\">\n");
                    cards.Append("        <summary>Recent console warnings/errors (").Append(note.recentLogs.Length).Append(")</summary>\n");
                    cards.Append("        <pre>");
                    for (int i = 0; i < note.recentLogs.Length; i++)
                    {
                        if (i > 0)
                            cards.Append('\n');
                        cards.Append(EscapeHtml(note.recentLogs[i] ?? ""));
                    }
                    cards.Append("</pre>\n");
                    cards.Append("      </details>\n");
                }
                cards.Append("    </div>\n");
                cards.Append("  </div>\n");
                cards.Append("</article>\n");
            }

            var pills = new StringBuilder();
            pills.Append("<button type=\"button\" class=\"pill active\" data-filter=\"\">All</button>");
            foreach (string cat in FeedbackCategories.All)
            {
                if (cat == "None")
                    continue;
                if (categoriesInUse.Contains(cat) || notes.Length > 0)
                {
                    pills.Append("<button type=\"button\" class=\"pill\" data-filter=\"")
                        .Append(EscapeHtml(cat)).Append("\">").Append(EscapeHtml(cat)).Append("</button>");
                }
            }
            foreach (string extra in categoriesInUse.OrderBy(c => c, StringComparer.OrdinalIgnoreCase))
            {
                if (!FeedbackCategories.All.Contains(extra, StringComparer.OrdinalIgnoreCase))
                {
                    pills.Append("<button type=\"button\" class=\"pill\" data-filter=\"")
                        .Append(EscapeHtml(extra)).Append("\">").Append(EscapeHtml(extra)).Append("</button>");
                }
            }

            string embeddedJson = JsonUtility.ToJson(index, false)
                .Replace("<", "\\u003c")
                .Replace(">", "\\u003e")
                .Replace("&", "\\u0026")
                .Replace("\u2028", "\\u2028")
                .Replace("\u2029", "\\u2029");

            var html = new StringBuilder();
            html.Append(@"<!doctype html>
<html lang=""en"">
<head>
<meta charset=""utf-8"">
<meta name=""viewport"" content=""width=device-width, initial-scale=1"">
<title>FrameNote Session &middot; ").Append(EscapeHtml(index.session ?? "")).Append(@"</title>
<style>
:root{
  --canvas:#18191c;
  --slate:#303135;
  --paper:#f7f4ed;
  --card:#fdfcf9;
  --rule:#dedcd5;
  --ink:#232321;
  --grey:#666662;
  --mist:#bbbbbf;
  --accent:#ff7a4a;
  --rust:#ab390f;
  --peach:#ffe8d6;
}
*{box-sizing:border-box}
body{margin:0;background:var(--paper);color:var(--ink);font:15px/1.5 system-ui,-apple-system,Segoe UI,Roboto,sans-serif}
header{background:var(--canvas);color:#f9f8f4;border-bottom:3px solid var(--accent);padding:20px 24px}
.wrap{width:min(1120px,94%);margin:0 auto}
.head-top{display:flex;flex-wrap:wrap;align-items:center;justify-content:space-between;gap:12px}
.brand{display:flex;align-items:center;gap:10px;font-size:20px;font-weight:700;letter-spacing:-.02em}
.brand-mark{width:14px;height:20px;background:var(--accent);clip-path:polygon(0 0,100% 0,100% 100%,50% 76%,0 100%)}
.session-meta{display:flex;flex-wrap:wrap;gap:14px;color:var(--mist);font:12px/1.4 ui-monospace,SFMono-Regular,Menlo,monospace}
.toolbar{display:flex;flex-wrap:wrap;align-items:center;justify-content:space-between;gap:12px;padding:18px 0;border-bottom:1px solid var(--rule);margin-bottom:20px}
.pills{display:flex;flex-wrap:wrap;gap:6px}
.pill{border:1px solid var(--rule);background:var(--card);color:var(--ink);border-radius:999px;padding:5px 12px;font-size:13px;font-weight:600;cursor:pointer}
.pill:hover{background:var(--peach);border-color:var(--accent)}
.pill.active{background:var(--canvas);color:#f9f8f4;border-color:var(--canvas)}
.search-box{display:flex;align-items:center;gap:10px;flex:1;justify-content:flex-end;min-width:220px}
#search{width:min(320px,100%);padding:7px 12px;border:1px solid var(--rule);border-radius:8px;background:var(--card);color:var(--ink);font:inherit;font-size:14px}
#search:focus{outline:2px solid var(--accent);border-color:var(--accent)}
.count{font-size:13px;color:var(--grey);white-space:nowrap}
.cards{display:grid;gap:18px;padding-bottom:48px}
.card{background:var(--card);border:1px solid var(--rule);border-radius:12px;overflow:hidden;box-shadow:0 4px 16px rgba(24,25,28,.05)}
.card.hidden{display:none}
.card-head{display:flex;flex-wrap:wrap;align-items:center;justify-content:space-between;gap:10px;padding:14px 18px;background:#f2efe7;border-bottom:1px solid var(--rule)}
.card-title{display:flex;flex-wrap:wrap;align-items:center;gap:10px}
.num{font:700 14px/1 ui-monospace,Menlo,monospace;background:var(--canvas);color:#f9f8f4;padding:5px 9px;border-radius:6px}
.scene{font-weight:600;color:var(--ink)}
.badge{font-size:12px;font-weight:700;padding:3px 9px;border-radius:999px;background:var(--peach);color:var(--rust)}
.badge-bug{background:#fde2df;color:#9e1c1c}
.badge-visual{background:#e2eefc;color:#1b4f91}
.badge-feel{background:#efe6fc;color:#54299c}
.badge-audio{background:#dff5ec;color:#156947}
.badge-idea{background:#fcf1d6;color:#7a5600}
.meta-row{display:flex;flex-wrap:wrap;gap:12px;font:12px/1.4 ui-monospace,Menlo,monospace;color:var(--grey)}
.card-body{display:grid;grid-template-columns:minmax(260px,420px) 1fr;gap:20px;padding:18px}
.media{display:flex;flex-direction:column;gap:10px}
.shot-btn{position:relative;display:block;width:100%;padding:0;border:1px solid var(--rule);border-radius:8px;background:var(--canvas);overflow:hidden;cursor:zoom-in}
.shot-btn img{display:block;width:100%;height:auto;max-height:280px;object-fit:contain}
.zoom-hint{position:absolute;right:8px;bottom:8px;background:rgba(24,25,28,.8);color:#fff;font-size:11px;padding:3px 7px;border-radius:4px;opacity:0;transition:opacity .15s}
.shot-btn:hover .zoom-hint{opacity:1}
.clip-wrap video{display:block;width:100%;border-radius:8px;background:var(--canvas)}
.audio-wrap{display:flex;align-items:center;gap:10px;background:#f2efe7;padding:8px 10px;border-radius:8px;border:1px solid var(--rule)}
.audio-wrap audio{flex:1;height:34px;min-width:0}
.audio-len{font:12px/1 ui-monospace,Menlo,monospace;color:var(--grey)}
.details{display:flex;flex-direction:column;gap:12px;min-width:0}
.note-text{margin:0;white-space:pre-wrap;word-break:break-word;font-size:15px;line-height:1.55}
.note-text.empty{color:var(--grey);font-style:italic}
.kv{margin:0;display:grid;grid-template-columns:repeat(auto-fit,minmax(180px,1fr));gap:8px 14px;padding:10px 12px;background:#f6f3ec;border:1px solid var(--rule);border-radius:8px}
.kv dt{font-size:11px;text-transform:uppercase;letter-spacing:.05em;color:var(--grey);margin:0 0 2px}
.kv dd{margin:0;font:12px/1.4 ui-monospace,Menlo,monospace;word-break:break-word}
.logs{border:1px solid var(--rule);border-radius:8px;background:#fbf9f4;padding:8px 12px}
.logs summary{cursor:pointer;font-size:13px;font-weight:600;color:var(--rust)}
.logs pre{margin:8px 0 0;font:12px/1.45 ui-monospace,Menlo,monospace;white-space:pre-wrap;word-break:break-word;color:var(--ink);max-height:220px;overflow:auto}
.empty-state{padding:48px 20px;text-align:center;color:var(--grey);border:1px dashed var(--rule);border-radius:12px;background:var(--card)}
.lightbox{position:fixed;inset:0;background:rgba(16,17,20,.9);display:none;align-items:center;justify-content:center;padding:24px;z-index:50}
.lightbox.open{display:flex}
.lightbox-inner{position:relative;max-width:95vw;max-height:92vh;display:flex;flex-direction:column;align-items:center;gap:10px}
.lightbox img{max-width:95vw;max-height:84vh;border-radius:8px;box-shadow:0 20px 50px rgba(0,0,0,.6)}
.lightbox-cap{color:#f9f8f4;font-size:13px}
.lightbox-close{position:fixed;top:16px;right:20px;background:var(--slate);color:#fff;border:0;border-radius:8px;padding:8px 14px;font-size:14px;font-weight:600;cursor:pointer}
@media(max-width:800px){.card-body{grid-template-columns:1fr}.search-box{justify-content:flex-start}}
</style>
</head>
<body>
<header>
  <div class=""wrap head-top"">
    <div class=""brand""><span class=""brand-mark""></span><span>FrameNote Session</span></div>
    <div class=""session-meta"">
      <span>Session ").Append(EscapeHtml(index.session ?? "")).Append(@"</span>
      <span>").Append(notes.Length).Append(notes.Length == 1 ? " note" : " notes").Append(@"</span>");
            if (!string.IsNullOrEmpty(firstUnity))
                html.Append("      <span>Unity ").Append(EscapeHtml(firstUnity)).Append("</span>\n");
            if (!string.IsNullOrEmpty(firstGame))
                html.Append("      <span>App ").Append(EscapeHtml(firstGame)).Append("</span>\n");
            html.Append(@"    </div>
  </div>
</header>
<main class=""wrap"">
  <div class=""toolbar"">
    <div class=""pills"" id=""pills"">").Append(pills).Append(@"</div>
    <div class=""search-box"">
      <input type=""search"" id=""search"" placeholder=""Search notes, scenes, logs..."" aria-label=""Search notes"">
      <span class=""count"" id=""count"">").Append(notes.Length).Append(notes.Length == 1 ? " note" : " notes").Append(@"</span>
    </div>
  </div>
  <div class=""cards"" id=""cards"">
").Append(cards);
            if (notes.Length == 0)
                html.Append("    <div class=\"empty-state\">No notes in this session.</div>\n");
            html.Append(@"  </div>
</main>
<div class=""lightbox"" id=""lightbox"" role=""dialog"" aria-modal=""true"" aria-hidden=""true"">
  <button type=""button"" class=""lightbox-close"" id=""lb-close"">Close (Esc)</button>
  <div class=""lightbox-inner"">
    <img id=""lb-img"" src="""" alt="""">
    <div class=""lightbox-cap"" id=""lb-cap""></div>
  </div>
</div>
<script id=""framenote-index"" type=""application/json"">").Append(embeddedJson).Append(@"</script>
<script>
(function(){
  var dataEl=document.getElementById('framenote-index');
  var indexData=null;
  try{indexData=JSON.parse(dataEl?dataEl.textContent:'{}');}catch(_){}
  var activeCat='';
  var query='';
  var cards=Array.prototype.slice.call(document.querySelectorAll('.card'));
  var countEl=document.getElementById('count');
  var pills=Array.prototype.slice.call(document.querySelectorAll('.pill'));
  function applyFilters(){
    var shown=0;
    var q=query.trim().toLowerCase();
    for(var i=0;i<cards.length;i++){
      var c=cards[i];
      var cat=c.getAttribute('data-category')||'';
      var hay=c.getAttribute('data-search')||'';
      var okCat=!activeCat||cat.toLowerCase()===activeCat.toLowerCase();
      var okQ=!q||hay.indexOf(q)!==-1;
      var show=okCat&&okQ;
      c.classList.toggle('hidden',!show);
      if(show)shown++;
    }
    if(countEl){
      var total=cards.length;
      countEl.textContent=shown===total?(total+(total===1?' note':' notes')):(shown+' of '+total+' notes');
    }
  }
  pills.forEach(function(p){
    p.addEventListener('click',function(){
      activeCat=p.getAttribute('data-filter')||'';
      pills.forEach(function(o){o.classList.toggle('active',o===p);});
      applyFilters();
    });
  });
  var search=document.getElementById('search');
  if(search){
    search.addEventListener('input',function(){query=search.value||'';applyFilters();});
  }
  var lb=document.getElementById('lightbox');
  var lbImg=document.getElementById('lb-img');
  var lbCap=document.getElementById('lb-cap');
  var lbClose=document.getElementById('lb-close');
  function closeLb(){
    if(!lb)return;
    lb.classList.remove('open');
    lb.setAttribute('aria-hidden','true');
    if(lbImg)lbImg.removeAttribute('src');
  }
  document.addEventListener('click',function(e){
    var btn=e.target&&e.target.closest?e.target.closest('.shot-btn'):null;
    if(btn&&lb&&lbImg){
      lbImg.src=btn.getAttribute('data-shot')||'';
      if(lbCap)lbCap.textContent=btn.getAttribute('data-caption')||'';
      lb.classList.add('open');
      lb.setAttribute('aria-hidden','false');
      return;
    }
    if(e.target===lb||e.target===lbClose)closeLb();
  });
  document.addEventListener('keydown',function(e){if(e.key==='Escape')closeLb();});
  window.__framenoteIndex=indexData;
})();
</script>
</body>
</html>
");
            return html.ToString();
        }

        public static string ToMarkdown(FeedbackIndex index)
        {
            index ??= new FeedbackIndex { session = "", notes = Array.Empty<FeedbackNote>() };
            var notes = index.notes ?? Array.Empty<FeedbackNote>();
            var md = new StringBuilder();
            md.Append("# FrameNote Session");
            if (!string.IsNullOrEmpty(index.session))
                md.Append(" `").Append(index.session).Append('`');
            md.Append("\n\n");

            if (notes.Length == 0)
            {
                md.Append("_No notes in this session._\n");
                return md.ToString();
            }

            foreach (var note in notes)
            {
                if (note == null)
                    continue;
                string category = FeedbackCategories.Normalize(note.category);
                md.Append("## Note ").Append(note.number.ToString("D2", CultureInfo.InvariantCulture));
                if (!string.IsNullOrEmpty(category))
                    md.Append(" · ").Append(category);
                md.Append("\n\n");

                string scene = string.IsNullOrEmpty(note.scene) ? "Untitled scene" : note.scene;
                md.Append("- **Scene:** ").Append(scene);
                if (!string.IsNullOrEmpty(note.scenePath))
                    md.Append(" (`").Append(note.scenePath).Append("`)");
                md.Append('\n');
                md.Append("- **Time / Frame:** ").Append(FormatClock(note.playSeconds))
                    .Append(" · Frame ").Append(note.frame.ToString(CultureInfo.InvariantCulture)).Append('\n');
                if (note.width > 0 && note.height > 0)
                    md.Append("- **Resolution:** ").Append(note.width).Append(" × ").Append(note.height).Append('\n');
                if (!string.IsNullOrEmpty(note.capturedUtc))
                    md.Append("- **Captured (UTC):** ").Append(note.capturedUtc).Append('\n');
                if (!string.IsNullOrEmpty(note.cameraPosition) || !string.IsNullOrEmpty(note.cameraRotation))
                    md.Append("- **Camera:** ").Append(note.cameraPosition ?? "")
                        .Append(string.IsNullOrEmpty(note.cameraRotation) ? "" : " · rot " + note.cameraRotation).Append('\n');

                var files = new System.Collections.Generic.List<string>();
                if (!string.IsNullOrEmpty(note.screenshot)) files.Add($"`{note.screenshot}`");
                if (!string.IsNullOrEmpty(note.video)) files.Add($"`{note.video}`");
                if (!string.IsNullOrEmpty(note.voice)) files.Add($"`{note.voice}` ({FormatClock(note.voiceSeconds)})");
                if (files.Count > 0)
                    md.Append("- **Attachments:** ").Append(string.Join(", ", files)).Append('\n');
                md.Append('\n');

                if (string.IsNullOrWhiteSpace(note.text))
                    md.Append("_No written note._\n\n");
                else
                    md.Append(note.text.Trim()).Append("\n\n");

                if (!string.IsNullOrEmpty(note.screenshot))
                    md.Append("![").Append("Note ").Append(note.number.ToString("D2", CultureInfo.InvariantCulture))
                        .Append("](").Append(note.screenshot).Append(")\n\n");

                if (note.recentLogs != null && note.recentLogs.Length > 0)
                {
                    md.Append("**Recent console warnings/errors:**\n\n```text\n");
                    foreach (string line in note.recentLogs)
                        md.Append(line ?? "").Append('\n');
                    md.Append("```\n\n");
                }
            }
            return md.ToString();
        }

        internal static string EscapeHtml(string value)
        {
            if (string.IsNullOrEmpty(value))
                return "";
            return value
                .Replace("&", "&amp;")
                .Replace("<", "&lt;")
                .Replace(">", "&gt;")
                .Replace("\"", "&quot;")
                .Replace("'", "&#39;");
        }

        private static string FormatClock(double seconds) =>
            TimeSpan.FromSeconds(Math.Max(0, seconds)).ToString(@"mm\:ss", CultureInfo.InvariantCulture);
    }
}
