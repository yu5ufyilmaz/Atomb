"""Defterin Deneyler sayfasındaki kitap minyatürleri (yazısız; ad etikete canlı basılır, etiket yerleri NotebookWorkspaceController.TargetPage.cs BookLabels).
python -X utf8 tools/art/notebook/make_books.py -> Assets/Resources/Notebook/Book{Folder,Manual,Binder,Notebook}.png
"""
import pathlib,subprocess,tempfile
from concurrent.futures import ThreadPoolExecutor
R=pathlib.Path('.').resolve(); W,H,S=150,106,4
I='stroke="#1a2933" stroke-width="2" stroke-linejoin="round"'
ring=''.join(f'<circle cx="17" cy="{y}" r="5"/>' for y in (29,54,79))
books={
'Folder':(f'<path d="M8 20L9 9Q10 6 14 6L50 7Q54 7 56 11L60 19L141 18Q145 18 145 22L144 95Q144 99 140 99L11 100Q7 100 7 96Z" fill="#c9a661" {I}/><path d="M66 18L68 12L138 11L139 18Z" fill="#f3eddc" {I}/>',(17,30,118,42)),
'Manual':(f'<path d="M12 88Q5 92 12 101L143 100L143 90Z" fill="#f3eddc" {I}/><path d="M22 95H141" stroke="#8d8674" stroke-width="1.4"/><path d="M14 7L143 6L144 90L13 90Q6 92 7 97L6 15Q7 7 14 7Z" fill="#3d5482" {I}/><path d="M20 7L20 90" stroke="#d9b45e" stroke-width="3"/>',(30,20,104,46)),
'Binder':(f'<path d="M7 8L143 7L144 99L8 100Z" fill="#5f7a60" {I}/><path d="M27 8L27 99" {I}/><g fill="#d5d3cb" {I}>{ring}</g>',(37,20,98,46)),
'Notebook':(f'<path d="M7 8L143 7L144 99L8 100Z" fill="#2f5a55" {I}/><path d="M7 8L25 8L25 99L8 100Z" fill="#8a4334" {I}/><path d="M121 7L143 7L143 29Z" fill="#8a4334" {I}/><path d="M144 77L144 99L122 99Z" fill="#8a4334" {I}/>',(34,22,98,44)),
}
def bake(item):
    name,(body,(x,y,w,h))=item
    html=f'''<meta charset=utf8><style>body{{margin:0}}svg{{display:block}}</style><svg width="{W*S}" height="{H*S}" viewBox="0 0 {W} {H}"><filter id="pen"><feTurbulence type="fractalNoise" baseFrequency=".045" numOctaves="2" seed="{len(name)}"/><feDisplacementMap in="SourceGraphic" scale="1.8"/></filter><g filter="url(#pen)">{body}<path d="M{x} {y}l{w} -1l0 {h}l-{w} 1z" fill="#f6f1e3" stroke="#1a2933" stroke-width="1.3"/></g></svg>'''
    with tempfile.TemporaryDirectory(ignore_cleanup_errors=True) as t:
        p=pathlib.Path(t)/'b.html'; p.write_text(html,encoding='utf8')
        subprocess.run([r'C:\Program Files\Google\Chrome\Application\chrome.exe','--headless=new','--disable-gpu',f'--user-data-dir={t}/c','--default-background-color=00000000',f'--window-size={W*S},{H*S}',f'--screenshot={R/f"Assets/Resources/Notebook/Book{name}.png"}',p.as_uri()],check=True,capture_output=True,timeout=50)
with ThreadPoolExecutor(4) as pool: list(pool.map(bake,books.items()))
