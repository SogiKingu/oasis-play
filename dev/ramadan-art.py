"""
Ramadan look, from the two pictures made in Gemini (dev/ramadan/): run  python dev/ramadan-art.py
  dev/ramadan/ramadan-bg.jpg        the games screen's oasis (oasis-bg.jpg) as a Ramadan night: crescent, lanterns and lights at the top corners
  dev/ramadan/ramadan-lantern.svg   one lantern on its string (viewBox 0 0 360 1100)
Makes:
  .../assets/images/ramadan.jpg   the background at 3840x2160, for the games screen in Ramadan
  .../assets/images/season.jpg    a copy of oasis-bg.jpg: the games screen's season layer the rest of the year
      (season.ps1 / Season.cs copy ramadan.jpg or oasis-bg.jpg to season.jpg before ES-DE opens; the theme draws it over oasis-bg.jpg)
  (both into the theme's two copies: payload/ES-DE/... is the one Make-Payload.ps1 packs, Tools/GameLauncher/esde-theme the one updates bring)
  payload/Tools/GameLauncher/icons/ramadan-lantern.png   the lantern at 720x2200 (twice what a 4K screen shows), for the start screen's top corners
The lantern is drawn from the SVG by a Chromium browser with no window (Brave, Chrome or Edge, headless). Needs Pillow.
"""
import os, shutil, subprocess, tempfile
from PIL import Image

REPO = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(REPO, 'dev', 'ramadan')
GL = os.path.join(REPO, 'payload', 'Tools', 'GameLauncher')
THEMES = [os.path.join(GL, 'esde-theme', 'assets', 'images'),
          os.path.join(REPO, 'payload', 'ES-DE', 'ES-DE', 'themes', 'linear-plus-es-de', 'assets', 'images')]
W, H = 3840, 2160


def browser():
    la, pf, pf86 = os.environ.get('LOCALAPPDATA', ''), os.environ.get('ProgramFiles', ''), os.environ.get('ProgramFiles(x86)', '')
    for p in [os.path.join(la, r'BraveSoftware\Brave-Browser\Application\brave.exe'), os.path.join(pf, r'BraveSoftware\Brave-Browser\Application\brave.exe'),
              os.path.join(pf, r'Google\Chrome\Application\chrome.exe'), os.path.join(la, r'Google\Chrome\Application\chrome.exe'),
              os.path.join(pf86, r'Microsoft\Edge\Application\msedge.exe'), '/usr/bin/chromium', '/usr/bin/google-chrome', '/usr/bin/brave-browser']:
        if p and os.path.exists(p):
            return p
    raise SystemExit('no Chromium browser found to draw the SVG')


def lantern_png(svg, out, w=720, h=2200):
    tmp = tempfile.mkdtemp()
    page = os.path.join(tmp, 'lantern.html')
    with open(page, 'w', encoding='utf-8') as f:
        f.write('<html><body style="margin:0;overflow:hidden;background:transparent">'
                f'<img src="file:///{svg.replace(os.sep, "/")}" style="width:{w}px;height:{h}px;display:block"></body></html>')
    shot = os.path.join(tmp, 'shot.png')
    subprocess.run([browser(), '--headless=new', '--disable-gpu', '--hide-scrollbars', '--force-device-scale-factor=1',
                    '--default-background-color=00000000', '--allow-file-access-from-files', f'--window-size={w},{h}',
                    f'--screenshot={shot}', 'file:///' + page.replace(os.sep, '/')], check=True, timeout=60,
                   stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    im = Image.open(shot).convert('RGBA')
    if im.size != (w, h):
        raise SystemExit(f'the browser drew {im.size}, not {(w, h)}')
    if im.getpixel((5, 5))[3] != 0:
        raise SystemExit('the lantern picture is not see-through around it')
    im.save(out, optimize=True)
    shutil.rmtree(tmp, ignore_errors=True)


def main():
    bg = Image.open(os.path.join(SRC, 'ramadan-bg.jpg')).convert('RGB')
    if abs(bg.width / bg.height - W / H) > 0.01:
        raise SystemExit(f'ramadan-bg.jpg is {bg.size}, not 16:9')
    bg = bg.resize((W, H), Image.LANCZOS)
    for d in THEMES:
        bg.save(os.path.join(d, 'ramadan.jpg'), quality=92, optimize=True)
        shutil.copyfile(os.path.join(d, 'oasis-bg.jpg'), os.path.join(d, 'season.jpg'))
        print('made', os.path.join(d, 'ramadan.jpg'), 'and season.jpg')
    out = os.path.join(GL, 'icons', 'ramadan-lantern.png')
    lantern_png(os.path.join(SRC, 'ramadan-lantern.svg'), out)
    print('made', out)


if __name__ == '__main__':
    main()
