// Oasis Play: a small Qt add-on that opens or joins Dolphin's own NetPlay room without its windows.
//
// Dolphin itself is not changed. Qt loads this file at its start when our launcher sets
//   QT_PLUGIN_PATH=<the folder that has generic/ in it>   QT_QPA_GENERIC_PLUGINS=oasisnetplay
// and with none of them set nothing here runs. What to do comes in the environment:
//   OASIS_NETPLAY          host | join   (address, port and name: Dolphin's own settings, given with -C)
//   OASIS_NETPLAY_GAME     host: the game's file name, as in Dolphin's list
//   OASIS_NETPLAY_PLAYERS  host: start when so many are in the room (2)
//   OASIS_NETPLAY_PADS     empty: a GameCube game. A Wii game: "gc", GameCube controllers (Dolphin gives those out by itself), or "wii", each
//                          player has a Wii Remote instead (the host gives them out)
//                          Each player's name says their place and how many play at their PC ("oasis2-1"): the controllers are given out by it
//   OASIS_NETPLAY_HERE     1 (Windows): the room is for this PC only, a tunnel brings the friend
//   OASIS_NETPLAY_OUT      a file that gets one line for each thing that happens. With ".stop" after its name: when that file comes, the
//                          room is left and Dolphin closes (the friend is gone). With ".pause": while that file is there the game waits
//                          (our menu is open), and Dolphin goes on talking to the friend's, which waits with it
// It finds everything by the name of its class or by Dolphin's own translation of it, so the language does not matter.
#include <QAbstractItemView>
#include <QAbstractProxyModel>
#include <QApplication>
#include <QComboBox>
#include <QDialog>
#include <QElapsedTimer>
#include <QEvent>
#include <QFile>
#include <QGenericPlugin>
#include <QGridLayout>
#include <QListWidget>
#include <QMessageBox>
#include <QPushButton>
#include <QTabWidget>
#include <QTableWidget>
#include <QTextEdit>
#include <QTimer>
#include <cstring>
#ifdef _WIN32
#include <winsock2.h>
#include <ws2tcpip.h>
#include <windows.h>
#else
#include <elf.h>
#include <link.h>
#include <netinet/in.h>
#include <sys/mman.h>
#include <sys/socket.h>
#include <unistd.h>
#endif

namespace
{
// The friend reaches the room through our own tunnel, from this same PC. Dolphin opens it to every network, and Windows then asks the
// player about its firewall: here it is opened to this PC only, so there is nothing to ask and nothing open to others.
#ifdef _WIN32
int WSAAPI BindHere(SOCKET s, const sockaddr* a, int n)
{
  sockaddr_in here;
  if (a && a->sa_family == AF_INET && n >= int(sizeof here)) { std::memcpy(&here, a, sizeof here); if (here.sin_addr.s_addr == INADDR_ANY) here.sin_addr.s_addr = htonl(INADDR_LOOPBACK); return ::bind(s, reinterpret_cast<sockaddr*>(&here), sizeof here); }
  return ::bind(s, a, n);
}
bool KeepRoomHere()
{
  auto* base = reinterpret_cast<BYTE*>(GetModuleHandleW(nullptr)); auto* nt = reinterpret_cast<IMAGE_NT_HEADERS*>(base + reinterpret_cast<IMAGE_DOS_HEADER*>(base)->e_lfanew);
  const auto real = reinterpret_cast<ULONG_PTR>(GetProcAddress(GetModuleHandleW(L"ws2_32.dll"), "bind")); const auto dir = nt->OptionalHeader.DataDirectory[IMAGE_DIRECTORY_ENTRY_IMPORT]; if (!real || !dir.VirtualAddress) return false;
  for (auto* d = reinterpret_cast<IMAGE_IMPORT_DESCRIPTOR*>(base + dir.VirtualAddress); d->Name; d++)
  {
    if (_stricmp(reinterpret_cast<char*>(base + d->Name), "ws2_32.dll") != 0) continue;
    for (auto* f = reinterpret_cast<IMAGE_THUNK_DATA*>(base + d->FirstThunk); f->u1.Function; f++)
    {
      if (f->u1.Function != real) continue;
      DWORD old = 0; if (!VirtualProtect(&f->u1.Function, sizeof(ULONG_PTR), PAGE_READWRITE, &old)) return false;
      f->u1.Function = reinterpret_cast<ULONG_PTR>(&BindHere); VirtualProtect(&f->u1.Function, sizeof(ULONG_PTR), old, &old); return true;
    }
  }
  return false;
}
#else
int BindHere(int s, const sockaddr* a, socklen_t n)
{
  sockaddr_in here;
  if (a && a->sa_family == AF_INET && n >= sizeof here) { std::memcpy(&here, a, sizeof here); if (here.sin_addr.s_addr == INADDR_ANY) here.sin_addr.s_addr = htonl(INADDR_LOOPBACK); return ::bind(s, reinterpret_cast<sockaddr*>(&here), sizeof here); }
  return ::bind(s, a, n);
}
// (the program's own table of functions: its line for bind)
bool KeepRoomHere()
{
  return dl_iterate_phdr([](dl_phdr_info* p, size_t, void*) -> int {
    // (the first one is the program itself)
    const auto base = p->dlpi_addr; const ElfW(Dyn)* d = nullptr; const ElfW(Phdr)* ro = nullptr;
    for (int i = 0; i < p->dlpi_phnum; i++) { if (p->dlpi_phdr[i].p_type == PT_DYNAMIC) d = reinterpret_cast<const ElfW(Dyn)*>(base + p->dlpi_phdr[i].p_vaddr); if (p->dlpi_phdr[i].p_type == PT_GNU_RELRO) ro = &p->dlpi_phdr[i]; }
    if (!d) return -1;
    const auto at = [base](ElfW(Addr) x) { return x < base ? x + base : x; };
    ElfW(Addr) sym = 0, str = 0, jmp = 0, rela = 0; size_t jmpn = 0, relan = 0;
    for (; d->d_tag != DT_NULL; d++)
      switch (d->d_tag)
      {
      case DT_SYMTAB: sym = at(d->d_un.d_ptr); break;
      case DT_STRTAB: str = at(d->d_un.d_ptr); break;
      case DT_JMPREL: jmp = at(d->d_un.d_ptr); break;
      case DT_PLTRELSZ: jmpn = d->d_un.d_val; break;
      case DT_RELA: rela = at(d->d_un.d_ptr); break;
      case DT_RELASZ: relan = d->d_un.d_val; break;
      }
    if (!sym || !str) return -1;
    bool done = false;
    const auto look = [&](ElfW(Addr) t, size_t size) {
      if (!t) return;
      for (auto* r = reinterpret_cast<const ElfW(Rela)*>(t); size >= sizeof *r; r++, size -= sizeof *r)
      {
        const auto type = ELF64_R_TYPE(r->r_info); if (type != R_X86_64_JUMP_SLOT && type != R_X86_64_GLOB_DAT) continue;
        const auto& s = reinterpret_cast<const ElfW(Sym)*>(sym)[ELF64_R_SYM(r->r_info)]; if (std::strcmp(reinterpret_cast<const char*>(str) + s.st_name, "bind") != 0) continue;
        const auto slot = base + r->r_offset; const size_t page = sysconf(_SC_PAGESIZE); auto* pg = reinterpret_cast<void*>(slot & ~(page - 1));
        if (mprotect(pg, page, PROT_READ | PROT_WRITE) != 0) continue;
        *reinterpret_cast<ElfW(Addr)*>(slot) = reinterpret_cast<ElfW(Addr)>(&BindHere); done = true;
        // (read only again where it was)
        if (ro && slot >= base + ro->p_vaddr && slot < base + ro->p_vaddr + ro->p_memsz) mprotect(pg, page, PROT_READ);
      }
    };
    look(jmp, jmpn); look(rela, relan);
    return done ? 1 : -1;
  }, nullptr) == 1;
}
#endif

bool Is(const QObject* o, const char* cls) { return o && !std::strcmp(o->metaObject()->className(), cls); }
QString Env(const char* n) { return qEnvironmentVariable(n); }

class NetPlay : public QObject
{
  Q_OBJECT
public:
  // (no parent: Qt deletes what a generic plugin gives it by itself, with a parent it was deleted twice and Dolphin crashed at its very end)
  NetPlay() : host(Env("OASIS_NETPLAY") == u"host"), players(qMax(1, qEnvironmentVariableIntValue("OASIS_NETPLAY_PLAYERS")))
  {
    if (!qEnvironmentVariableIsSet("OASIS_NETPLAY_PLAYERS")) players = 2;
    clock.start(); qApp->installEventFilter(this);
    connect(&timer, &QTimer::timeout, this, &NetPlay::Tick); timer.start(100);
    Say("loaded");
    if (Env("OASIS_NETPLAY_HERE") == u"1") { bare = !KeepRoomHere(); Say(bare ? "room open to the network" : "room on this pc only"); }
  }

private:
  enum Step { Start, Room, Playing, Done };
  Step step = Start; const QString stop = Env("OASIS_NETPLAY_OUT") + QStringLiteral(".stop"), hold = Env("OASIS_NETPLAY_OUT") + QStringLiteral(".pause");
  bool host; int players, seen = 0; qint64 tried = -100000, odd = 0, left = -1, shut = -1, begun = -1; bool busy = false, given = false, stopped = false, closing = false, held = false, bare = false; QString last;
  QElapsedTimer clock; QTimer timer;

  void Say(const QString& s)
  {
    if (QFile f(Env("OASIS_NETPLAY_OUT")); f.open(QIODevice::Append)) f.write(QByteArray::number(clock.elapsed()) + ' ' + s.toUtf8() + '\n');
  }
  static QWidget* Top(const char* cls)
  {
    for (auto* w : QApplication::topLevelWidgets()) if (Is(w, cls)) return w;
    return nullptr;
  }
  static QString Tr(const char* ctx, const char* s) { return QCoreApplication::translate(ctx, s); }

  // Dolphin's windows are there and work, they are only never put on the screen; the game's own window is not touched
  bool eventFilter(QObject* o, QEvent* e) override
  {
    if (e->type() == QEvent::Polish && o->isWidgetType() && static_cast<QWidget*>(o)->isWindow())
    {
      auto* w = static_cast<QWidget*>(o);
      const bool box = qobject_cast<QMessageBox*>(w) != nullptr;
      if (Is(w, "MainWindow") || Is(w, "NetPlaySetupDialog") || Is(w, "NetPlayDialog") || Is(w, "PadMappingDialog") || Is(w, "ChunkedProgressDialog") || (box && step != Playing))
        w->setAttribute(Qt::WA_DontShowOnScreen);
      if (box && step != Playing)
        QTimer::singleShot(0, w, [this, b = static_cast<QMessageBox*>(w)] { last = b->text(); Say("message " + last); b->reject(); });
    }
    // closed on this PC (else the game ended because the other side's did)
    if (e->type() == QEvent::Close && !closing && !stopped && (Is(o, "RenderWidget") || Is(o, "MainWindow"))) { closing = true; shut = clock.elapsed(); Say("closed here"); }
    if (Is(o, "RenderWidget"))
    {
      // (the game can start between two looks, before the room was seen)
      if (e->type() == QEvent::Show && (step == Room || step == Start)) { if (step == Start) Say(host ? "hosting" : "joined"); step = Playing; begun = clock.elapsed(); Say("started"); }
      else if ((e->type() == QEvent::Hide || e->type() == QEvent::DeferredDelete) && step == Playing) End("stopped", 0);
    }
    return false;
  }
  void End(const QString& why, int code)
  {
    if (stopped) return;
    stopped = true; step = Done; Say(why); timer.stop();
    // the room closed the way its own button does, then Dolphin
    QTimer::singleShot(0, this, [code] { if (auto* room = Top("NetPlayDialog")) { room->hide(); QMetaObject::invokeMethod(room, "rejected"); } QCoreApplication::exit(code); });
  }

  // the row of our game in Dolphin's list: its number and title there ("" while the list is still filling), and which it is among the ones
  // that look the same (a translated copy beside the game has the same number and title)
  struct Game { QString id, title; int nth = 0; };
  static Game Find(QWidget* main, const QString& file)
  {
    for (auto* v : main->findChildren<QAbstractItemView*>())
    {
      auto* p = qobject_cast<QAbstractProxyModel*>(v->model()); auto* m = p ? p->sourceModel() : nullptr;
      if (!Is(m, "GameListModel")) continue;
      for (int r = 0; r < m->rowCount(); r++)
      {
        bool hit = false; for (int c = 0; c < m->columnCount() && !hit; c++) hit = m->index(r, c).data().toString() == file;
        if (!hit) continue;
        Game g{m->index(r, IdColumn).data().toString(), m->index(r, TitleColumn).data().toString()};
        for (int k = 0; k < r; k++) if (m->index(k, IdColumn).data().toString() == g.id && m->index(k, TitleColumn).data().toString() == g.title) g.nth++;
        return g;
      }
    }
    return {};
  }
  static constexpr int TitleColumn = 2, IdColumn = 5;

  static bool InFront(QWidget* w)
  {
#ifdef _WIN32
    return GetForegroundWindow() == reinterpret_cast<HWND>(w->winId());   // (Qt thinks it is when it is not)
#else
    return w->isActiveWindow();
#endif
  }
  void Front(QWidget* w)
  {
    w->raise(); w->activateWindow();
#ifdef _WIN32
    // (Windows lets a program in the background only blink: the front window's input joined for a moment, as Shot.cs's Front does)
    HWND h = reinterpret_cast<HWND>(w->winId()), f = GetForegroundWindow();
    const DWORD me = GetCurrentThreadId(), t = f ? GetWindowThreadProcessId(f, nullptr) : 0; const bool join = t && t != me && AttachThreadInput(me, t, TRUE);
    BringWindowToTop(h); SetForegroundWindow(h); if (join) AttachThreadInput(me, t, FALSE);
#endif
    Say("to the front");
  }

  void Tick()
  {
    if (bare && host && step == Start) { End("failed the room would be open to the network", 1); return; }
    if (busy) return;   // (a message box of Dolphin's runs its own loop inside a step)
    // the game in front, also when another window came there while the room was looked for (Dolphin has none to show until then)
    if (begun >= 0 && clock.elapsed() - begun > 300)
    {
      auto* w = step == Playing && shut < 0 ? Top("RenderWidget") : nullptr;
      if (!w || clock.elapsed() - begun > 4000) begun = -1; else if (!InFront(w)) Front(w);   // (looked at for a few seconds: the other window may come late)
    }
    // a Wii game is asked to turn itself off, as by the console's own button, but it goes on only with the other side's controllers and that side
    // has stopped by then: Dolphin would wait for it most of a minute. So the room is left first, then the game is closed a second time, and
    // Dolphin stops it itself (what the game saved is kept either way)
    if (shut >= 0 && clock.elapsed() - shut > 500 && !Env("OASIS_NETPLAY_PADS").isEmpty())
    {
      shut = -1; auto* game = step == Playing ? Top("RenderWidget") : nullptr; if (!game) return;
      Say("closed again");
      // (hidden first: a room still shown asks its connection to stop the game when the game stops, and that one is gone by then: Dolphin crashed)
      if (auto* room = Top("NetPlayDialog")) { room->hide(); QMetaObject::invokeMethod(room, "rejected"); }
      QTimer::singleShot(100, this, [this] { if (auto* w = step == Playing ? Top("RenderWidget") : nullptr) w->close(); });
      return;
    }
    if (left >= 0) { if (clock.elapsed() - left > 6000) End("stopped late", 0); return; }
    if (QFile::exists(stop))
    {
      // a game that runs is closed as its own window's X does, and the room after it (the window hides: End)
      Say("told to stop"); left = shut = clock.elapsed(); closing = true;
      auto* game = step == Playing ? Top("RenderWidget") : nullptr; if (game) game->close(); else End("left", 0);
      return;
    }
    busy = true;
    if (step == Start) Begin(); else if (step == Room) Watch(); else if (step == Playing && QFile::exists(hold) != held) Hold();
    busy = false;
  }
  static QObject* Menu(QWidget* main)
  {
    for (auto* w : main->findChildren<QWidget*>()) if (Is(w, "MenuBar")) return w;
    return nullptr;
  }
  // Dolphin's own Pause and Play
  void Hold()
  {
    auto* main = Top("MainWindow"); auto* menu = main ? Menu(main) : nullptr; if (!menu) return;
    held = !held; QMetaObject::invokeMethod(menu, held ? "Pause" : "Play"); Say(held ? "paused" : "goes on");
  }
  void Begin()
  {
    if (auto* room = Top("NetPlayDialog"); room && room->isVisible()) { step = Room; Say(host ? "hosting" : "joined"); return; }
    if (clock.elapsed() > 60000) { End(last.isEmpty() ? "failed timeout" : "failed " + last, 1); return; }
    auto* main = Top("MainWindow"); if (!main || clock.elapsed() - tried < 1000) return;
    auto* menu = Menu(main); if (!menu) return;
    Game g; if (host && (g = Find(main, Env("OASIS_NETPLAY_GAME"))).id.isEmpty()) return;
    tried = clock.elapsed();
    QMetaObject::invokeMethod(menu, "StartNetPlay");
    auto* setup = qobject_cast<QDialog*>(main->findChild<QDialog*>() ? FindSetup(main) : nullptr); if (!setup) return;
    auto* tabs = setup->findChild<QTabWidget*>(); if (!tabs) return;
    tabs->setCurrentIndex(host ? 1 : 0);
    if (host)
    {
      // (the list is by name, and the ones with the same name stay in the order of Dolphin's own list)
      auto* list = tabs->widget(1)->findChild<QListWidget*>(); QListWidgetItem* it = nullptr; int k = 0;
      for (int i = 0; list && i < list->count(); i++)
      {
        const auto t = list->item(i)->text(); if (!t.contains("(" + g.id + ")") && !t.contains("(" + g.id + ",")) continue;
        if (!it) it = list->item(i);
        if (t.startsWith(g.title) && k++ == g.nth) { it = list->item(i); break; }
      }
      if (!it) return;
      list->setCurrentItem(it);
    }
    setup->accept();
  }
  static QDialog* FindSetup(QWidget* main) { for (auto* d : main->findChildren<QDialog*>()) if (Is(d, "NetPlaySetupDialog")) return d; return nullptr; }

  // how many play at the PC of the one with this name, and its place ("oasis2-1": the second PC, one player)
  static int Here(const QString& name) { const int k = name.indexOf(u"oasis"); return k >= 0 && k + 7 < name.size() ? qBound(1, name.at(k + 7).digitValue(), 4) : 1; }
  static int Place(const QString& name, int other) { const int k = name.indexOf(u"oasis"); return k >= 0 && k + 7 < name.size() ? name.at(k + 5).digitValue() : other; }

  // Dolphin's own window for who has which controller: the first ones are the host's, the next the friends', in the order of their places. Its
  // rows: GameCube ports 1, Wii Remotes 4; in each box "None", then the players as they came in
  void Give(QWidget* room)
  {
    QPushButton* open = nullptr;
    for (auto* b : room->findChildren<QPushButton*>()) if (b->text() == Tr("NetPlayDialog", "Assign Controller Ports")) open = b;
    if (!open || !open->isEnabled()) { End("failed no controllers", 1); return; }
    bool ok = false;
    QTimer::singleShot(0, this, [this, &ok] {
      auto* w = qobject_cast<QDialog*>(QApplication::activeModalWidget()); if (!Is(w, "PadMappingDialog")) w = qobject_cast<QDialog*>(Top("PadMappingDialog"));
      if (!w) return;
      auto* grid = qobject_cast<QGridLayout*>(w->layout());
      auto box = [grid](int row, int i) { auto* it = grid ? grid->itemAtPosition(row, i) : nullptr; return it ? qobject_cast<QComboBox*>(it->widget()) : nullptr; };
      const bool remotes = Env("OASIS_NETPLAY_PADS") == u"wii"; int done = 0; QList<int> who; auto* names = box(remotes ? 4 : 1, 0); if (!names) return;
      for (int place = 0; place < 10; place++)
        for (int i = 1; i < names->count(); i++) if (Place(names->itemText(i), i) == place) for (int n = Here(names->itemText(i)); n > 0; n--) who.append(i);
      for (int i = 0; i < 4; i++)
      {
        auto *gc = box(1, i), *wii = box(4, i); if (!gc || !wii || wii->count() <= players) continue;
        (remotes ? gc : wii)->setCurrentIndex(0); (remotes ? wii : gc)->setCurrentIndex(i < who.size() ? who[i] : 0); done++;
      }
      ok = done == 4; w->accept();
    });
    open->click();   // (comes back when the window is closed)
    if (!ok) { End("failed controllers", 1); return; }
    given = true; Say(Env("OASIS_NETPLAY_PADS") == u"wii" ? "wii remotes" : "controllers");
  }

  void Watch()
  {
    auto* room = Top("NetPlayDialog"); if (!room || !room->isVisible()) { End("failed closed", 1); return; }
    auto* list = room->findChild<QTableWidget*>(); if (!list) return;
    if (list->rowCount() != seen) { seen = list->rowCount(); Say("players " + QString::number(seen)); }
    if (auto* chat = room->findChild<QTextEdit*>(); chat && chat->toPlainText().contains(Tr("NetPlayDialog", "Lost connection to NetPlay server..."))) { End("lost", 1); return; }
    if (!host || seen < players) { odd = 0; return; }
    bool same = true; QString other;
    for (int r = 0; r < seen; r++) if (auto* c = list->item(r, 1); !c || c->text() != Tr("NetPlayDialog", "OK")) { same = false; if (c && c->text() != u"?") other = c->text(); }
    if (!same)
    {
      if (other.isEmpty()) { odd = 0; return; }   // (still looking at their copy)
      if (!odd) odd = clock.elapsed(); else if (clock.elapsed() - odd > 3000) End("other-game " + other, 1);
      return;
    }
    // (a GameCube game with one player at each PC: Dolphin gives them out by itself)
    bool more = false; for (int r = 0; r < seen; r++) if (auto* c = list->item(r, 0); c && Here(c->text()) > 1) more = true;
    if (!given && (more || Env("OASIS_NETPLAY_PADS") == u"wii")) { Give(room); return; }
    for (auto* b : room->findChildren<QPushButton*>())
      if (b->text() == Tr("NetPlayDialog", "Start") && b->isEnabled()) { Say("starting"); b->click(); return; }
  }
};
}  // namespace

class OasisNetPlayPlugin : public QGenericPlugin
{
  Q_OBJECT
  Q_PLUGIN_METADATA(IID QGenericPluginFactoryInterface_iid FILE "oasis.json")
public:
  QObject* create(const QString& name, const QString&) override
  {
    // (Dolphin's children, if it starts any, do not load it again)
    qunsetenv("QT_QPA_GENERIC_PLUGINS");
    return name == u"oasisnetplay" && qApp && qobject_cast<QApplication*>(qApp) && !Env("OASIS_NETPLAY").isEmpty() ? new NetPlay : nullptr;
  }
};
#include "oasisnetplay.moc"
