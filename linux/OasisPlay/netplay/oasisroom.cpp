// Oasis Play: a small Qt add-on that takes Lichii into a room for local wireless play without a press and without its windows.
//
// Lichii itself is not changed. Qt loads this file at its start when our launcher sets
//   QT_PLUGIN_PATH=<the folder that has generic/ in it>   QT_QPA_GENERIC_PLUGINS=oasisroom
// and with none of them set nothing here runs. What to do comes in the environment:
//   OASIS_ROOM        127.0.0.1's port the room is at (ours on this PC, or the tunnel to the friend's: SwitchPlay.cs)
//   OASIS_ROOM_NICK   the name in the room (no game shows it)
//   OASIS_ROOM_PASS   its password
//   OASIS_ROOM_OUT    a file that gets one line for each thing that happens
// Lichii is started with the game as always. It reads the game's updates before it opens the game, and this add-on joins the room in that time,
// with Lichii's own window for it (Multiplayer > Direct Connect to Room), which is there and works but is never put on the screen.
// It finds everything by its name in Lichii's own code, so the language does not matter.
#include <QAction>
#include <QApplication>
#include <QDialog>
#include <QElapsedTimer>
#include <QEvent>
#include <QFile>
#include <QGenericPlugin>
#include <QLineEdit>
#include <QMessageBox>
#include <QPushButton>
#include <QTimer>
#include <cstring>

namespace
{
bool Is(const QObject* o, const char* cls) { return o && !std::strcmp(o->metaObject()->className(), cls); }
QString Env(const char* n) { return qEnvironmentVariable(n); }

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
  }

private:
  enum Step { Start, Joining, In, Done };
  Step step = Start; const QString out; int tries = 0; qint64 asked = 0; bool busy = false;
  QElapsedTimer clock; QTimer timer;

  void Say(const QString& s) { if (QFile f(out); f.open(QIODevice::Append)) f.write(QByteArray::number(clock.elapsed()) + ' ' + s.toUtf8() + '\n'); }
  static QWidget* Main() { for (auto* w : QApplication::topLevelWidgets()) if (Is(w, "MainWindow")) return w; return nullptr; }
  static QDialog* Find(QWidget* main, const char* cls) { for (auto* d : main->findChildren<QDialog*>()) if (Is(d, cls)) return d; return nullptr; }
  /// the front and the keyboard back to the game, from windows that were never on the screen
  static void Front()
  {
    auto* m = Main(); if (!m) return;
    m->activateWindow(); if (QApplication::activeWindow() != m) QApplication::setActiveWindow(m);
    for (auto* w : m->findChildren<QWidget*>()) if (Is(w, "GRenderWindow") && w->isVisible()) { w->setFocus(); break; }
  }
  static QString Tr(const char* ctx, const char* s) { return QCoreApplication::translate(ctx, s); }

  // the two windows of a room and the messages about it are never on the screen; anything else Lichii has to say is shown as always
  bool eventFilter(QObject* o, QEvent* e) override
  {
    if (e->type() == QEvent::Polish && o->isWidgetType() && static_cast<QWidget*>(o)->isWindow())
    {
      auto* w = static_cast<QWidget*>(o);
      if (Is(w, "DirectConnectWindow") || Is(w, "ClientRoomWindow")) { w->setAttribute(Qt::WA_DontShowOnScreen); w->setAttribute(Qt::WA_ShowWithoutActivating); }
      else if (auto* box = qobject_cast<QMessageBox*>(w)) Message(box);
    }
    // (Lichii opens the room's own window once it is in)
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
    // (its OK is pressed: Lichii asks which button it was, not how the box ended)
    if (running) { Say("the game was up first"); QTimer::singleShot(0, box, [box] { if (auto* ok = box->button(QMessageBox::Ok)) ok->click(); else box->reject(); }); return; }
    const bool in = step == In; Say((in ? "lost " : "no ") + box->text().simplified());
    QTimer::singleShot(0, box, [box] { box->reject(); });
    if (in) step = Done; else { step = Start; asked = clock.elapsed(); }   // (asked again a little later)
  }
  void Tick()
  {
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
    // (Lichii's children, if it starts any, do not load it again)
    qunsetenv("QT_QPA_GENERIC_PLUGINS");
    return name == u"oasisroom" && qApp && qobject_cast<QApplication*>(qApp) && !Env("OASIS_ROOM").isEmpty() ? new Room : nullptr;
  }
};
#include "oasisroom.moc"
