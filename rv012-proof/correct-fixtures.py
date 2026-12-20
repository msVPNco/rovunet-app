"""Re-run the unchanged Preview.16 product with selectors adapted to Review 02.
Only the two fixture source files may change. The installed binary stays the
one whose CSS and 205 checks were already verified by RV-WIN-012.
"""
from pathlib import Path
import hashlib,sys
root=Path(sys.argv[1])/'src/Rovunet.Desktop'
def digest(b):return hashlib.sha256(b).hexdigest()
def change(name,expected,edits):
 p=root/name;old=p.read_bytes()
 assert digest(old)==expected,(name,digest(old))
 s=old.decode().replace('\r\n','\n')
 for a,b in edits:
  assert s.count(a)==1,(name,a,s.count(a))
  s=s.replace(a,b)
 p.write_bytes(s.replace('\n','\r\n').encode())
 print(name,'fixture-only change',digest(old),'->',digest(p.read_bytes()))
change('UiHtml29Smoke.cs','54846949d8c9d6d05debbfce908772c2c4352aafafb7e1d08b802288e49a8575',[
 ('Quote(groupSelector+" .actions button:first-child")','Quote(groupSelector+" .actions button[aria-expanded]")'),
])
change('UiHtmlNavigation30Smoke.cs','5e6fa3d4b538cf4c76ac28798fba5dec389d68fcb718cad50a4c1846278acd31',[
 ('async Task Click(string expression){await html29.CoreWebView2.ExecuteScriptAsync("("+expression+").click()").WaitAsync(TimeSpan.FromSeconds(4));}',
  'async Task Click(string expression){if(!await Wait(expression+"!=null"))throw new InvalidOperationException("Missing action at "+phase);await html29.CoreWebView2.ExecuteScriptAsync("("+expression+").click()").WaitAsync(TimeSpan.FromSeconds(4));}'),
 ('await Click(Find(L.Text("SECTION_GENERAL"),".topbar "));await Click(Find(L.Text("SETTINGS"),".native-page "));checks["wide_menu_settings_opens_from_html"]',
  'await Click(Find(L.Text("SECTION_GENERAL"),".topbar "));if(!await Wait("document.querySelector(\'.page-title\')?.textContent==="+JsonSerializer.Serialize(L.Text("SECTION_GENERAL"))))throw new InvalidOperationException("General menu did not open");await Click(Find(L.Text("SETTINGS"),".native-page "));checks["wide_menu_settings_opens_from_html"]'),
 ('await Click(Find(L.Text("SECTION_GENERAL"),".topbar "));await Click(Find(L.Text("ABOUT"),".native-page "));checks["wide_menu_about_opens_from_html"]',
  'await Click(Find(L.Text("SECTION_GENERAL"),".topbar "));if(!await Wait("document.querySelector(\'.page-title\')?.textContent==="+JsonSerializer.Serialize(L.Text("SECTION_GENERAL"))))throw new InvalidOperationException("General menu did not open");await Click(Find(L.Text("ABOUT"),".native-page "));checks["wide_menu_about_opens_from_html"]'),
 ('await Click(Find(L.Text("SECTION_GENERAL"),".topbar "));await Click(Find(L.Text("DNS_SCANNER"),".native-page "));checks["resolver_menu_opens_from_html"]',
  'await Click(Find(L.Text("SECTION_GENERAL"),".topbar "));if(!await Wait("document.querySelector(\'.page-title\')?.textContent==="+JsonSerializer.Serialize(L.Text("SECTION_GENERAL"))))throw new InvalidOperationException("General menu did not open");await Click(Find(L.Text("DNS_SCANNER"),".native-page "));checks["resolver_menu_opens_from_html"]'),
])
