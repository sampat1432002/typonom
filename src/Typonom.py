"""Lets Typonom read and fix what you write in Sublime Text. https://github.com/sampat1432002/typonom

Sublime Text shows other apps nothing of its text, so Typonom asks here, over a pipe that only your Windows account can open.
This answers and never speaks first. Typonom asks only while Sublime Text is in front and it isn't paused.
Only prose is handed over: plain text, Markdown and commit messages, never code.
"""
import json
import os
import threading
import time

import sublime
import sublime_plugin

NAME = os.environ.get('TYPONOM_PIPE') or 'Typonom.Sublime.' + os.environ.get('USERNAME', '')       # pipes are shared by everyone signed in
PROSE = ('.txt', '.text', '.md', '.markdown', '.mdown', '.mkd')
MOST = 12000
sent = {'stamp': None}          # the text Typonom has, so offsets can be translated and nothing is sent twice
shape = {'key': None}
left = {'key': None, 'at': 0}
stopped = None


def readable(v):
    if v is None or v.is_loading() or v.is_read_only() or v.settings().get('is_widget') or (hasattr(v, 'element') and v.element()):
        return False
    base = (v.scope_name(0).split() or [''])[0]
    if 'markdown' in base or base.startswith('text.git.commit'):
        return True
    name = v.file_name()
    if base.startswith('source.') or os.path.basename(name or '').lower() == 'cmakelists.txt':      # code, whatever it is saved as
        return False
    return os.path.splitext(name)[1].lower() in PROSE if name else base.startswith('text.plain')


# Typonom counts in UTF-16, where an emoji is two; Sublime Text counts it as one.
def units(text, i):
    return i + sum(1 for c in text[:i] if c > '\uffff')


def points(text, u):
    if len(text) == units(text, len(text)):
        return u
    n = 0
    for i, c in enumerate(text):
        if n >= u:
            return i
        n += 2 if c > '\uffff' else 1
    return len(text)


def left_out(v):
    """Blanked, not read: code blocks, and in a commit message Git's own notes and the changes it lists under the cut line."""
    key = (v.id(), v.change_count(), v.settings().get('syntax'))
    if left['key'] != key or time.time() - left['at'] > 0.4:        # Sublime Text colours in the background, so what is code can show up a moment later
        skip = v.find_by_selector('markup.raw.block, meta.frontmatter, markup.raw.code-fence, text.git.commit comment')
        cut = v.find('^. -{24} >8 -{24}$', 0) if v.match_selector(0, 'text.git.commit') else None
        if cut is not None and cut.begin() >= 0:
            skip.append(sublime.Region(cut.begin(), v.size()))
        left.update(key=key, at=time.time(), skip=skip)
    return left['skip']


def read(v):
    a, b = 0, v.size()
    if b > MOST:                # a long file: the lines on screen
        r = v.visible_region()
        if len(v.sel()) and v.sel()[0] and r.cover(v.sel()[0]).size() <= MOST:
            r = r.cover(v.sel()[0])                 # and what is selected, even where it runs off screen
        r = v.line(r)
        a, b = r.begin(), r.end()
        if b - a > MOST:        # stop between two lines, never halfway through a word
            b = v.line(a + MOST).begin()
            b = b if b > a else a + MOST
    skip = [(max(r.begin(), a) - a, min(r.end(), b) - a) for r in left_out(v) if r.begin() < b and r.end() > a]
    stamp = '%d.%d.%d.%d.%d' % (v.id(), v.change_count(), a, b, hash(tuple(skip)))
    if sent['stamp'] != stamp:
        text = raw = v.substr(sublime.Region(a, b))
        for s, e in skip:
            text = text[:s] + ''.join(c if c == '\n' else ' ' for c in text[s:e]) + text[e:]
        sent.update(stamp=stamp, text=text, raw=raw, start=a, whole=b - a == v.size())
    return sent


def boxes(v, a, b):
    """One box per row on screen, in window coordinates."""
    h, out = v.line_height(), []
    (x, y), (x2, y2) = v.text_to_window(a), v.text_to_window(b)
    if y == y2:
        return [[x, y, x2 - x, h]]
    for p in range(a, min(b, a + 300)):
        px, py = v.text_to_window(p)
        if out and out[-1][1] == py:
            out[-1][2] = px - out[-1][0] + v.em_width()
        else:
            out.append([px, py, v.em_width(), h])
    return out


def look(q):
    w = sublime.active_window()
    v = w.active_view() if w else None
    if not readable(v):
        return {'ok': False}
    t, pos, size = read(v), v.viewport_position(), v.viewport_extent()
    x, y = v.layout_to_window(pos)
    key = (t['stamp'], pos, size, x, y, v.line_height())
    if shape['key'] != key:
        lines, h = [], v.line_height()
        for r in v.split_by_newlines(v.visible_region())[:200]:
            if r.empty():
                continue
            (ax, ay), (bx, by) = v.text_to_window(r.begin()), v.text_to_window(r.end())
            lines.append([ax, ay, bx - ax, h] if ay == by else [x, ay, size[0], by - ay + h])
        shape.update(key=key, lines=lines)
    sel = v.sel()[0] if len(v.sel()) else sublime.Region(0, 0)
    a, b = sel.begin() - t['start'], sel.end() - t['start']
    inside = 0 <= a and b <= len(t['text'])
    i, j = (a, b) if inside and a < b else (0, len(t['text']))
    out = {'ok': True, 'hwnd': w.hwnd(), 'id': v.id(), 'name': os.path.basename(v.file_name()) if v.file_name() else v.name(), 'stamp': t['stamp'], 'whole': t['whole'], 'code': t['text'][i:j] != t['raw'][i:j],
           'field': [x, y, size[0], size[1]], 'lines': shape['lines'], 'sel': [units(t['text'], a), units(t['text'], b)] if inside else [-1, -1]}
    if q.get('have') != t['stamp']:
        out['text'] = t['text']
    return out


def current(q):
    """The view Typonom is talking about, if it is still in front and unchanged."""
    w = sublime.active_window()
    v = w.active_view() if w else None
    return v if readable(v) and read(v)['stamp'] == q.get('stamp') else None


def spots(q):
    v = current(q)
    if v is None:
        return {'ok': False}
    text, start = sent['text'], sent['start']
    return {'ok': True, 'spots': [boxes(v, start + points(text, a), start + points(text, b)) for a, b in q['spots']]}


def swap(q):
    v = current(q)
    if v is None:
        return {'ok': False}
    a = sent['start'] + points(sent['text'], q['at'])
    if v.substr(sublime.Region(a, a + len(q['old']))) != q['old']:
        return {'ok': False}
    v.run_command('typonom_swap', {'a': a, 'b': a + len(q['old']), 'text': q['new']})
    return {'ok': v.substr(sublime.Region(a, a + len(q['new']))) == q['new']}


class TyponomSwapCommand(sublime_plugin.TextCommand):
    """One replacement, one undo step. The caret stays where it was in the sentence."""
    def run(self, edit, a, b, text):
        def moved(p):
            return p if p <= a else p + len(text) - (b - a) if p >= b else min(p, a + len(text))
        keep = [sublime.Region(moved(r.a), moved(r.b)) for r in self.view.sel()]
        self.view.replace(edit, sublime.Region(a, b), text)
        self.view.sel().clear()
        for r in keep:
            self.view.sel().add(r)

    def is_visible(self):
        return False


DO = {'look': look, 'spots': spots, 'swap': swap}


def answer(q):
    """Runs on Sublime Text's own thread, so the text can't change halfway through."""
    box, done = {'ok': False}, threading.Event()
    state = {'late': False}

    def run():
        try:
            if not state['late']:
                box.update(DO[q['do']](q))
        except Exception as e:
            box['ok'] = False
            print('Typonom: ' + type(e).__name__)       # never the text itself
        done.set()
    sublime.set_timeout(run, 0)
    if not done.wait(1):
        state['late'] = True
        return {'ok': False}
    return box


def talk(f, stop):
    # Another account could open a pipe with this name first. Only the real Typonom can know what is in this file.
    with open(os.path.join(os.environ['APPDATA'], 'Typonom', NAME + '.key')) as k:
        key = k.read().strip()
    buf = b''
    while not stop.is_set():
        while b'\n' not in buf:
            got = f.read(65536)
            if not got:
                return
            buf += got
        line, buf = buf.split(b'\n', 1)
        q = json.loads(line.decode('utf-8'))
        if stop.is_set() or not key or q.get('key') != key:
            return
        out = json.dumps(answer(q)).encode('ascii') + b'\n'
        while out:
            out = out[f.write(out):]


def serve(stop):
    while not stop.is_set():
        try:
            with open('\\\\.\\pipe\\' + NAME, 'r+b', 0) as f:
                talk(f, stop)
        except (OSError, ValueError):
            pass                # Typonom isn't running
        stop.wait(2)


def plugin_loaded():
    global stopped
    stopped = threading.Event()
    t = threading.Thread(target=serve, args=(stopped,))
    t.daemon = True
    t.start()


def plugin_unloaded():
    if stopped:
        stopped.set()
