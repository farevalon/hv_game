// Render ```mermaid fences (pymdownx.superfences emits <pre class="mermaid"><code>…</code></pre>).
// The code is moved into a plain <div> first, so highlight.js cannot touch it.
document.addEventListener("DOMContentLoaded", () => {
  if (typeof mermaid === "undefined") return;
  const blocks = document.querySelectorAll("pre.mermaid");
  for (const pre of blocks) {
    const div = document.createElement("div");
    div.className = "mermaid";
    div.textContent = pre.textContent;
    pre.replaceWith(div);
  }
  mermaid.initialize({ startOnLoad: false, securityLevel: "strict", theme: "default" });
  mermaid.run({ querySelector: "div.mermaid" });
});
