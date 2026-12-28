const button = document.getElementById("lang");
const texts = [...document.querySelectorAll("[data-tr]")].map(e => [e, e.textContent, e.dataset.tr]);
const pictures = [...document.querySelectorAll("[data-tr-src]")].map(e => [e, e.getAttribute("src"), e.alt]);
const titles = [document.title, "SoloTab: istediğin siteyi Windows programına çevir"];
let turkish = false;

function language(tr) {
  turkish = tr;
  document.documentElement.lang = tr ? "tr" : "en";
  document.title = titles[+tr];
  for (const [e, en, trText] of texts) e.textContent = tr ? trText : en;
  for (const [e, src, alt] of pictures) [e.src, e.alt] = tr ? [e.dataset.trSrc, e.dataset.trAlt] : [src, alt];
  button.textContent = tr ? "English" : "Türkçe";
  button.lang = tr ? "en" : "tr";
}
const stored = () => { try { return localStorage.getItem("lang"); } catch { return null; } };
button.addEventListener("click", () => {
  language(!turkish);
  try { localStorage.setItem("lang", turkish ? "tr" : "en"); } catch { }
});
language((stored() ?? navigator.language.slice(0, 2)) === "tr");
