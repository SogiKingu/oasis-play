// Oasis Play: a small Qt add-on that takes Lichii (Switch) or Azahar (3DS) into a room for local wireless play without a press and without
// its windows. The two come from one family: the window for a room is the same in both, by the same names.
//
// Neither is changed. Qt loads this file at its start when our launcher sets
//   QT_PLUGIN_PATH=<the folder that has generic/ in it>   QT_QPA_GENERIC_PLUGINS=oasisroom
// and with none of them set nothing here runs. What to do comes in the environment:
//   OASIS_ROOM        127.0.0.1's port the room is at (ours on this PC, or the tunnel to the friend's: SwitchPlay.cs, ThreeDsPlay.cs)
//   OASIS_ROOM_NICK   the name in the room (no game shows it)
//   OASIS_ROOM_PASS   its password
//   OASIS_ROOM_OUT    a file that gets one line for each thing that happens
// and for a 3DS game, where the lower screen is touched:
//   OASIS_ROOM_SDL    our own SDL3, the controller is read with it here
//   OASIS_ROOM_TOUCH  how the two screens are laid out: stack, side, single, large
// The emulator is started with the game as always. Lichii reads the game's updates before it opens the game, and this add-on joins the room in
// that time (Azahar has the game open already; its games look for others only much later), with the emulator's own window for it (Multiplayer >
// Direct Connect to Room), which is there and works but is never put on the screen.
// It finds everything by its name in the emulator's own code, so the language does not matter.
#include <QAction>
#include <QApplication>
#include <QDialog>
#include <QElapsedTimer>
#include <QEvent>
#include <QFile>
#include <QGenericPlugin>
#include <QLibrary>
#include <QLineEdit>
#include <QMessageBox>
#include <QMouseEvent>
#include <QPainter>
#include <QPushButton>
#include <QTimer>
#include <algorithm>
#include <cmath>
#include <csignal>
#include <cstdint>
#include <cstring>

namespace
{
bool Is(const QObject* o, const char* cls) { return o && !std::strcmp(o->metaObject()->className(), cls); }
QString Env(const char* n) { return qEnvironmentVariable(n); }

QWidget* Game()
{
  for (auto* t : QApplication::topLevelWidgets()) for (auto* w : t->findChildren<QWidget*>()) if (Is(w, "GRenderWindow") && w->isVisible()) return w;
  return nullptr;
}

/// 3DS: the right stick moves a pointer over the lower screen and pressing it touches there; pressing the left one changes which screen is the big
/// one. As in RetroArch's 3DS (its core), with which these games are played alone: Azahar itself has only the mouse for it.
class Touch : public QWidget
{
  Q_OBJECT
public:
  Touch() : QWidget(nullptr, Qt::Tool | Qt::FramelessWindowHint | Qt::WindowStaysOnTopHint | Qt::WindowTransparentForInput | Qt::WindowDoesNotAcceptFocus | Qt::NoDropShadowWindowHint), lib(Env("OASIS_ROOM_SDL")), kind(Env("OASIS_ROOM_TOUCH"))
  {
    setAttribute(Qt::WA_TranslucentBackground); setAttribute(Qt::WA_ShowWithoutActivating); setAttribute(Qt::WA_TransparentForMouseEvents); setAttribute(Qt::WA_QuitOnClose, false);
    auto get = [this](auto& f, const char* n) { f = reinterpret_cast<std::decay_t<decltype(f)>>(lib.resolve(n)); return f != nullptr; };
    ok = get(hint, "SDL_SetHint") && get(init, "SDL_Init") && get(update, "SDL_UpdateGamepads") && get(list, "SDL_GetGamepads") && get(open, "SDL_OpenGamepad") && get(close, "SDL_CloseGamepad") && get(axis, "SDL_GetGamepadAxis") && get(button, "SDL_GetGamepadButton") && get(release, "SDL_free") && get(there, "SDL_GamepadConnected");
    if (!ok) return;
    hint("SDL_JOYSTICK_ALLOW_BACKGROUND_EVENTS", "1"); hint("SDL_JOYSTICK_ENHANCED_REPORTS", "0"); hint("SDL_NO_SIGNAL_HANDLERS", "1"); ok = init(0x2000);   // (SDL_INIT_GAMEPAD)
    if (!ok) return;
    clock.start(); connect(&timer, &QTimer::timeout, this, &Touch::Tick); timer.setTimerType(Qt::PreciseTimer); timer.start(16);
  }
  bool Works() const { return ok; }

private:
  using Pad = void*;
  QLibrary lib; const QString kind; bool ok = false; QTimer timer; QElapsedTimer clock; qint64 last = 0, looked = -5000, moved = -5000;
  bool (*hint)(const char*, const char*) = nullptr; bool (*init)(uint32_t) = nullptr; void (*update)() = nullptr; uint32_t* (*list)(int*) = nullptr; Pad (*open)(uint32_t) = nullptr; void (*close)(Pad) = nullptr;
  int16_t (*axis)(Pad, int) = nullptr; bool (*button)(Pad, int) = nullptr; void (*release)(void*) = nullptr; bool (*there)(Pad) = nullptr;
  QList<Pad> pads; double x = -1, y = -1; bool down = false, swapWas = false;

  static QAction* Swap() { for (auto* t : QApplication::topLevelWidgets()) if (auto* a = t->findChild<QAction*>(QStringLiteral("action_Screen_Layout_Swap_Screens"))) return a; return nullptr; }
  /// where the lower screen is in the game's window (Azahar's framebuffer_layout.cpp); empty: not shown
  QRectF Lower(QSizeF s, bool swapped) const
  {
    if (kind == u"single")
    {
      if (!swapped) return {};
      const double k = std::min(s.width() / 320, s.height() / 240); return { (s.width() - 320 * k) / 2, (s.height() - 240 * k) / 2, 320 * k, 240 * k };
    }
    const double less = kind == u"large" ? 4 : 1, bigW = swapped ? 320 : 400, smallW = std::floor((swapped ? 400 : 320) / less), smallH = std::floor(240 / less); const bool under = kind == u"stack";
    const double w = under ? std::max(bigW, smallW) : bigW + smallW, h = under ? 240 + smallH : 240, k = std::min(s.width() / w, s.height() / h), left = (s.width() - w * k) / 2, top = (s.height() - h * k) / 2;
    if (swapped) return { under ? left + (w - 320) * k / 2 : left, top, 320 * k, 240 * k };
    return under ? QRectF(left + (w - smallW) * k / 2, top + 240 * k, smallW * k, smallH * k) : QRectF(left + bigW * k, top + (240 - smallH) * k, smallW * k, smallH * k);
  }
  void Look()
  {
    for (auto p : pads) close(p);
    pads.clear(); int n = 0; if (auto* l = list(&n)) { for (int i = 0; i < n; i++) if (auto p = open(l[i])) pads += p; release(l); }
  }
  void Send(QWidget* g, QEvent::Type t, bool held)
  {
    const QPointF at(x, y); QMouseEvent e(t, at, g->mapToGlobal(at), t == QEvent::MouseMove ? Qt::NoButton : Qt::LeftButton, held ? Qt::LeftButton : Qt::NoButton, Qt::NoModifier); QCoreApplication::sendEvent(g, &e);
  }
  void Tick()
  {
    const qint64 now = clock.elapsed(); const double t = std::min<qint64>(now - last, 50) / 1000.0; last = now; update();
    if (now - looked > 3000) { looked = now; int n = 0; if (auto* l = list(&n)) release(l); if (n != pads.size() || std::any_of(pads.begin(), pads.end(), [this](Pad p) { return !there(p); })) Look(); }
    auto* g = Game(); auto* swap = Swap(); if (!g) { hide(); return; }
    // (our menu over the game, or another window: what is pressed there is not for the game)
    const bool mine = QApplication::activeWindow() && (QApplication::activeWindow() == g->window() || g->window()->isAncestorOf(QApplication::activeWindow())); double sx = 0, sy = 0; bool press = false, change = false;
    if (mine) for (auto p : pads)
    {
      const double ax = axis(p, 2) / 32767.0, ay = axis(p, 3) / 32767.0; if (std::abs(ax) > .15 && std::abs(ax) > std::abs(sx)) sx = ax; if (std::abs(ay) > .15 && std::abs(ay) > std::abs(sy)) sy = ay;
      press |= button(p, 8); change |= button(p, 7);
    }
    if (change && !swapWas && swap && !down) swap->trigger(); swapWas = change;
    const auto r = Lower(g->size(), swap && swap->isChecked()); if (r.isEmpty()) { if (down) { down = false; Send(g, QEvent::MouseButtonRelease, false); } hide(); return; }
    if (x < 0) { x = r.center().x(); y = r.center().y(); }
    const double ox = x, oy = y; x = std::clamp(x + sx * r.width() * 3 * t, r.left() + 1, r.right() - 2); y = std::clamp(y + sy * r.height() * 3 * t, r.top() + 1, r.bottom() - 2);
    if (press != down) { down = press; Send(g, down ? QEvent::MouseButtonPress : QEvent::MouseButtonRelease, down); moved = now; }
    else if (down && (x != ox || y != oy)) Send(g, QEvent::MouseMove, true);
    if (sx != 0 || sy != 0) moved = now;
    if (!mine || now - moved > 4000) { hide(); return; }
    const int size = std::max(18, int(r.height() / 11)) | 1; const QRect to(g->mapToGlobal(QPoint(int(x) - size / 2, int(y) - size / 2)), QSize(size, size)); if (geometry() != to) setGeometry(to); if (!isVisible()) show(); update_();
  }
  bool drawn = false; void update_() { if (drawn != down) { drawn = down; QWidget::update(); } }
  void paintEvent(QPaintEvent*) override
  {
    QPainter p(this); p.setRenderHint(QPainter::Antialiasing); const double s = width(), w = std::max(2.0, s / 9); const QPointF c(s / 2, s / 2);
    for (auto [col, wide] : { std::pair{ QColor(0, 0, 0, 170), w * 2 }, std::pair{ down ? QColor(255, 196, 120) : QColor(255, 255, 255), w } })
    {
      p.setPen(QPen(col, wide, Qt::SolidLine, Qt::RoundCap)); p.drawLine(QPointF(c.x(), w), QPointF(c.x(), s - w)); p.drawLine(QPointF(w, c.y()), QPointF(s - w, c.y()));
    }
  }
};

/// Linux: asked to close from outside (SIGTERM). Azahar's own SDL takes that for itself and nothing comes of it, unless someone had it first: we do,
/// and its window is closed as with the mouse
volatile std::sig_atomic_t askedToClose = 0;

class Room : public QObject
{
  Q_OBJECT
public:
  // (no parent: Qt deletes what a generic plugin gives it by itself)
  Room() : out(Env("OASIS_ROOM_OUT"))
  {
    clock.start(); qApp->installEventFilter(this);
    connect(&timer, &QTimer::timeout, this, &Room::Tick); timer.start(50);
    Say("loaded");
    if (!Env("OASIS_ROOM_SDL").isEmpty()) QTimer::singleShot(0, this, [this] { auto* t = new Touch; Say(t->Works() ? "pointer" : "no pointer"); });
  }

private:
  enum Step { Start, Joining, In, Done };
  Step step = Start; const QString out; int tries = 0; qint64 asked = 0; bool busy = false, running = false;
  QElapsedTimer clock; QTimer timer;

  void Say(const QString& s) { if (QFile f(out); f.open(QIODevice::Append)) f.write(QByteArray::number(clock.elapsed()) + ' ' + s.toUtf8() + '\n'); }
  static QWidget* Main() { for (auto* w : QApplication::topLevelWidgets()) if (Is(w, "MainWindow") || Is(w, "GMainWindow")) return w; return nullptr; }
  static QDialog* Find(QWidget* main, const char* cls) { for (auto* d : main->findChildren<QDialog*>()) if (Is(d, cls)) return d; return nullptr; }
  /// the front and the keyboard back to the game, from windows that were never on the screen
  static void Front()
  {
    auto* m = Main(); if (!m) return;
    m->activateWindow(); if (QApplication::activeWindow() != m) QApplication::setActiveWindow(m);
    if (auto* g = Game()) g->setFocus();
  }
  static QString Tr(const char* ctx, const char* s) { return QCoreApplication::translate(ctx, s); }

  // the two windows of a room and the messages about it are never on the screen; anything else the emulator has to say is shown as always
  bool eventFilter(QObject* o, QEvent* e) override
  {
    if (e->type() == QEvent::Polish && o->isWidgetType() && static_cast<QWidget*>(o)->isWindow())
    {
      auto* w = static_cast<QWidget*>(o);
      if (Is(w, "DirectConnectWindow") || Is(w, "ClientRoomWindow")) { w->setAttribute(Qt::WA_DontShowOnScreen); w->setAttribute(Qt::WA_ShowWithoutActivating); }
      else if (auto* box = qobject_cast<QMessageBox*>(w)) Message(box);
    }
    // (the emulator opens the room's own window once it is in)
    if (e->type() == QEvent::Show && Is(o, "ClientRoomWindow"))
    {
      if (step != In) { step = In; Say("joined"); }
      QTimer::singleShot(0, o, [w = static_cast<QWidget*>(o)] { w->hide(); Front(); });
    }
    return false;
  }
  void Message(QMessageBox* box)
  {
    const bool running = box->text().startsWith(Tr("NetworkMessage", "Joining a room when the game is already running is discouraged and can cause the room feature not to work correctly.\nProceed anyway?").left(40));
    if (!running && box->windowTitle() != Tr("ErrorManager", "Error")) return;
    // (never one that blocks the others: a box off the screen that did leaves the game's window without its keys, also when it is gone)
    box->setWindowModality(Qt::NonModal); box->setAttribute(Qt::WA_DontShowOnScreen); box->setAttribute(Qt::WA_ShowWithoutActivating);
    // (its OK is pressed: the emulator asks which button it was, not how the box ended)
    if (running) { Say("the game was up first"); QTimer::singleShot(0, box, [box] { if (auto* ok = box->button(QMessageBox::Ok)) ok->click(); else box->reject(); }); return; }
    const bool in = step == In; Say((in ? "lost " : "no ") + box->text().simplified());
    QTimer::singleShot(0, box, [box] { box->reject(); });
    if (in) step = Done; else { step = Start; asked = clock.elapsed(); }   // (asked again a little later)
  }
  void Tick()
  {
    if (askedToClose) { if (auto* m = Main()) { askedToClose = 0; Say("asked to close"); m->close(); return; } }
#ifndef _WIN32
    if (!running && Env("OASIS_ROOM_TOUCH") != u"") std::signal(SIGTERM, [](int) { askedToClose = 1; });   // (Azahar only)
#endif
    // (the emulator's children, if it starts any, do not load it again. Only now: Azahar on Windows makes a QApplication first that it throws away)
    if (!running) { running = true; qunsetenv("QT_QPA_GENERIC_PLUGINS"); }
    if (busy || step == Done || step == In) return;
    if (step == Joining) { if (clock.elapsed() - asked > 15000) { Say("no answer"); step = Start; } return; }
    if (tries >= 6) { step = Done; Say("failed"); return; }
    if (tries && clock.elapsed() - asked < 1500) return;
    auto* main = Main(); if (!main || !main->isVisible()) { if (clock.elapsed() > 60000) { step = Done; Say("failed no window"); } return; }
    auto* open = main->findChild<QAction*>(QStringLiteral("action_Connect_To_Room")); if (!open) { step = Done; Say("failed no room menu"); return; }
    busy = true; tries++; asked = clock.elapsed(); step = Joining; open->trigger();
    auto* w = Find(main, "DirectConnectWindow"); auto line = [w](const char* n) { return w ? w->findChild<QLineEdit*>(QString::fromLatin1(n)) : nullptr; };
    auto *nick = line("nickname"), *ip = line("ip"), *port = line("port"), *pass = line("password"); auto* go = w ? w->findChild<QPushButton*>(QStringLiteral("connect")) : nullptr;
    if (!nick || !ip || !port || !pass || !go) { step = Done; Say("failed no form"); if (w) w->hide(); busy = false; return; }
    nick->setText(Env("OASIS_ROOM_NICK")); ip->setText(QStringLiteral("127.0.0.1")); port->setText(Env("OASIS_ROOM")); pass->setText(Env("OASIS_ROOM_PASS"));
    Say("joining"); go->click(); if (w->isVisible()) QTimer::singleShot(0, w, [w] { w->hide(); Front(); });
    busy = false;
  }
};
}  // namespace

class OasisRoomPlugin : public QGenericPlugin
{
  Q_OBJECT
  Q_PLUGIN_METADATA(IID QGenericPluginFactoryInterface_iid FILE "oasisroom.json")
public:
  QObject* create(const QString& name, const QString&) override
  {
    return name == u"oasisroom" && qApp && qobject_cast<QApplication*>(qApp) && !Env("OASIS_ROOM").isEmpty() ? new Room : nullptr;
  }
};
#include "oasisroom.moc"
