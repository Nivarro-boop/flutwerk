#!/bin/bash
# Lokale Sicherung mit neutralem Autor
git add -A 2>/dev/null && git -c user.name="Flutwerk" -c user.email="flutwerk@localhost" commit -qm "$1

Co-Authored-By: Claude Opus 5.6 <noreply@anthropic.com>" && git log --oneline | head -1
