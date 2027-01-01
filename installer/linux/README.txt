Trout-ulator for Linux

Run without installing:
    ./trout-ulator

Install for the current user (no root; menu entry, icon, the command trout-ulator in ~/.local/bin):
    ./install.sh
Remove:
    ./install.sh --uninstall

The program is self-contained: no .NET runtime is needed. It needs an X11 desktop (or XWayland), fontconfig and the
ICU library (libicu), which common distributions have. Settings and history are in ~/.config/Trout-ulator.
