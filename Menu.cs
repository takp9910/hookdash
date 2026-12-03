using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text.Json;
using Raylib_cs;
using static Raylib_cs.Raylib;

namespace DdNetProto;

static partial class Program
{
    // ─── СТИЛЬ DDNET ДЛЯ МЕНЮ ПАУЗЫ ───
    static int UpdateDdnetPauseMenu()
    {
        BeginDrawing();
        
        RenderGame(1.0f);
        DrawRectangle(0, 0, GetScreenWidth(), GetScreenHeight(), new Color(0, 0, 0, 180));

        // Возможность выйти из паузы по ESC
        if (IsKeyPressed(KeyboardKey.Escape)) 
        {
            EndDrawing();
            return 1; // Продолжить
        }

        int screenW = GetScreenWidth();
        int screenH = GetScreenHeight();

        // Верхняя панель
        DrawRectangle(0, 0, screenW, 40, new Color(40, 40, 45, 255));
        DrawTextEx(gameFont, Ui("Игра", "Game"), new Vector2(20, 10), 20f, 1f, Color.White);
        DrawTextEx(gameFont, Ui("Игроки", "Players"), new Vector2(100, 10), 20f, 1f, new Color(180, 180, 180, 255));
        DrawTextEx(gameFont, Ui("Информация", "Info"), new Vector2(220, 10), 20f, 1f, new Color(180, 180, 180, 255));
        DrawTextEx(gameFont, Ui("Настройки", "Settings"), new Vector2(380, 10), 20f, 1f, new Color(180, 180, 180, 255));
        
        string timeStr = DateTime.Now.ToString("HH:mm:ss");
        Vector2 timeSize = MeasureTextEx(gameFont, timeStr, 20f, 1f);
        DrawTextEx(gameFont, timeStr, new Vector2(screenW - timeSize.X - 60, 10), 20f, 1f, new Color(200, 200, 200, 255));

        // Нижняя панель
        DrawRectangle(0, screenH - 60, screenW, 60, new Color(40, 40, 45, 255));

        int result = 0;

        if (DrawDDNetButton(new Rectangle(20, screenH - 50, 150, 40), Ui("Продолжить", "Resume"), true)) result = 1;
        if (DrawDDNetButton(new Rectangle(180, screenH - 50, 120, 40), Ui("Респавн", "Respawn"))) result = 2;
        if (DrawDDNetButton(new Rectangle(310, screenH - 50, 120, 40), Ui("Настройки", "Settings"))) result = 3;

        int rightX = screenW - 20;
        if (DrawDDNetButton(new Rectangle(rightX - 140, screenH - 50, 140, 40), Ui("В главное меню", "Main Menu"))) result = 4;
        if (DrawDDNetButton(new Rectangle(rightX - 280, screenH - 50, 130, 40), Ui("Выйти", "Quit"))) result = 5;

        string hint = Ui("ESC - вернуться в игру", "ESC - resume");
        Vector2 hintSize = MeasureTextEx(gameFont, hint, 16f, 1f);
        DrawTextEx(gameFont, hint, new Vector2(screenW / 2f - hintSize.X / 2f, screenH - 35), 16f, 1f, new Color(120, 120, 120, 255));

        EndDrawing();
        return result;
    }

    static bool DrawDDNetButton(Rectangle rect, string text, bool isHighlighted = false)
    {
        bool hover = CheckCollisionPointRec(GetMousePosition(), rect);
        
        Color bgColor;
        Color textColor;

        if (isHighlighted || hover)
        {
            bgColor = new Color(80, 80, 90, 255);
            textColor = Color.White;
        }
        else
        {
            bgColor = new Color(60, 60, 65, 255);
            textColor = new Color(200, 200, 200, 255);
        }

        DrawRectangleRounded(rect, 0.2f, 4, bgColor);
        
        Vector2 textSize = MeasureTextEx(gameFont, text, 18f, 1f);
        DrawTextEx(gameFont, text, new Vector2(rect.X + (rect.Width - textSize.X) / 2, rect.Y + (rect.Height - textSize.Y) / 2), 18f, 1f, textColor);

        return hover && IsMouseButtonPressed(MouseButton.Left);
    }

    // ─── ОСТАЛЬНЫЕ МЕНЮ ───
    static bool DrawButton(Rectangle rect, string text, Color baseColor, Color hoverColor, float fontSize = 24f)
    {
        bool hover = CheckCollisionPointRec(GetMousePosition(), rect);
        float scale = hover ? 1.05f : 1.0f;
        Rectangle drawRect = new(rect.X - (rect.Width * (scale - 1) / 2), rect.Y - (rect.Height * (scale - 1) / 2), rect.Width * scale, rect.Height * scale);

        Color currentColor = hover ? hoverColor : baseColor;
        DrawRectangleRounded(new Rectangle(drawRect.X + 5, drawRect.Y + 5, drawRect.Width, drawRect.Height), 0.3f, 6, new Color(0, 0, 0, 120));
        DrawRectangleRounded(drawRect, 0.3f, 6, currentColor);
        DrawRectangleRoundedLines(drawRect, 0.3f, 6, 1f, new Color(255, 255, 255, hover ? 100 : 30));

        Vector2 textSize = MeasureTextEx(gameFont, text, fontSize, 2f);
        DrawTextEx(gameFont, text, new Vector2(drawRect.X + (drawRect.Width - textSize.X) / 2, drawRect.Y + (drawRect.Height - textSize.Y) / 2), fontSize, 2f, Color.White);

        return hover && IsMouseButtonPressed(MouseButton.Left);
    }

    static void DrawMenuBackground()
    {
        DrawRectangleGradientV(0, 0, GetScreenWidth(), GetScreenHeight(), new Color(16, 21, 40, 255), new Color(7, 10, 18, 255));
        int gs = 60;
        float offsetX = (menuBgTime * 20) % gs;
        float offsetY = (menuBgTime * 10) % gs;
        Color gridColor = new Color(120, 160, 255, 15);
        for (float x = -gs + offsetX; x < GetScreenWidth() + gs; x += gs)
            for (float y = -gs + offsetY; y < GetScreenHeight() + gs; y += gs)
                DrawCircle((int)x, (int)y, 2f, gridColor);
    }

    static int UpdateMainMenu()
    {
        BeginDrawing();
        DrawMenuBackground();
        int cx = GetScreenWidth() / 2;
        int cy = GetScreenHeight() / 2;

        string title = "HOOK JUMP";
        Vector2 tw = MeasureTextEx(gameFont, title, 80f, 8f);
        DrawTextEx(gameFont, title, new Vector2(cx - tw.X / 2 + 4, cy - 220 + 4), 80f, 8f, new Color(0, 0, 0, 150));
        DrawTextEx(gameFont, title, new Vector2(cx - tw.X / 2, cy - 220), 80f, 8f, new Color(120, 200, 255, 255));

        Rectangle playBtn = new(cx - 140, cy - 60, 280, 55);
        Rectangle editorBtn = new(cx - 140, cy + 10, 280, 55);
        Rectangle settingsBtn = new(cx - 140, cy + 80, 280, 55);
        Rectangle exitBtn = new(cx - 140, cy + 150, 280, 55);

        int result = 0;
        if (DrawButton(playBtn, Ui("ИГРАТЬ", "PLAY"), new Color(50, 100, 200, 255), new Color(80, 150, 255, 255))) result = 1;
        if (DrawButton(editorBtn, Ui("РЕДАКТОР", "EDITOR"), new Color(80, 120, 60, 255), new Color(100, 180, 80, 255))) result = 2;
        if (DrawButton(settingsBtn, Ui("НАСТРОЙКИ", "SETTINGS"), new Color(100, 100, 100, 255), new Color(140, 140, 140, 255))) result = 3;
        if (DrawButton(exitBtn, Ui("ВЫХОД", "EXIT"), new Color(150, 50, 50, 255), new Color(200, 80, 80, 255))) Environment.Exit(0);

        DrawTextEx(gameFont, "v0.3 Alpha", new Vector2(GetScreenWidth() - 120, GetScreenHeight() - 30), 16f, 1f, new Color(100, 120, 150, 255));
        DrawTextEx(gameFont, "F11 - Fullscreen", new Vector2(20, GetScreenHeight() - 30), 16f, 1f, new Color(100, 120, 150, 255));

        EndDrawing();
        return result;
    }

    static int UpdateSettingsMenu()
    {
        BeginDrawing();
        if (previousScreen == GameScreen.Menu) DrawMenuBackground();
        else { RenderGame(1.0f); DrawRectangle(0, 0, GetScreenWidth(), GetScreenHeight(), new Color(6, 9, 16, 220)); }

        int cx = GetScreenWidth() / 2;
        int cy = GetScreenHeight() / 2;

        string title = Ui("НАСТРОЙКИ", "SETTINGS");
        Vector2 tw = MeasureTextEx(gameFont, title, 64f, 4f);
        DrawTextEx(gameFont, title, new Vector2(cx - tw.X / 2, cy - 200), 64f, 4f, new Color(234, 243, 255, 255));

        string fsText = isFullscreen ? Ui("ПОЛНЫЙ ЭКРАН: ВКЛ", "FULLSCREEN: ON") : Ui("ПОЛНЫЙ ЭКРАН: ВЫКЛ", "FULLSCREEN: OFF");
        Rectangle fsBtn = new(cx - 150, cy - 60, 300, 50);
        if (DrawButton(fsBtn, fsText, new Color(80, 80, 120, 255), new Color(100, 100, 160, 255), 20f)) SwitchFullscreen();

        Rectangle backBtn = new(cx - 150, cy + 50, 300, 50);
        int result = 0;
        if (DrawButton(backBtn, Ui("НАЗАД", "BACK"), new Color(150, 50, 50, 255), new Color(200, 80, 80, 255), 22f)) result = 1;

        EndDrawing();
        return result;
    }

    static int customMapScroll = 0;
    static readonly string[] MapNames =
    {
        "01 — Разминка", "02 — Разрывы", "03 — Башни", "04 — Лабиринт", "05 — Испытание"
    };
    static readonly string[] MapDescriptions =
    {
        "Простая трасса для знакомства с крюком",
        "Прыжки через широкие пропасти",
        "Вертикальный подъём по платформам",
        "Узкие проходы и смена высоты",
        "Длинная комбинированная трасса"
    };
    static string GetMapPath(int index) => Path.Combine("Maps", $"map{index + 1}.json");

    static int UpdateMapSelectMenu()
    {
        RefreshCustomMaps();
        BeginDrawing();
        DrawMenuBackground();
        int w = GetScreenWidth(), h = GetScreenHeight();
        string title = Ui("ВЫБОР КАРТЫ", "SELECT A MAP");
        Vector2 size = MeasureTextEx(gameFont, title, 48f, 3f);
        DrawTextEx(gameFont, title, new Vector2(w / 2f - size.X / 2f, 28), 48f, 3f, Color.White);
        DrawTextEx(gameFont, Ui("Встроенные карты", "Built-in maps"), new Vector2(32, 100), 22f, 1f, new Color(160, 195, 240, 255));

        int result = 0;
        const int cardW = 330, cardH = 78, gap = 14;
        int startX = w / 2 - (cardW * 2 + gap) / 2;
        int startY = 135;
        for (int i = 0; i < 5; i++)
        {
            int col = i % 2, row = i / 2;
            Rectangle card = new(startX + col * (cardW + gap), startY + row * (cardH + 10), cardW, cardH);
            bool hover = CheckCollisionPointRec(GetMousePosition(), card);
            DrawRectangleRounded(card, 0.08f, 6, hover ? new Color(65,105,160,255) : new Color(35,46,70,255));
            DrawRectangleRoundedLines(card, 0.08f, 6, 1f, new Color(100, 150, 220, 180));
            DrawTextEx(gameFont, MapNames[i], new Vector2(card.X + 16, card.Y + 12), 21f, 1f, Color.White);
            DrawTextEx(gameFont, MapDescriptions[i], new Vector2(card.X + 16, card.Y + 43), 14f, 1f, new Color(190,205,230,255));
            if (hover && IsMouseButtonPressed(MouseButton.Left)) result = i + 1;
        }

        int customY = startY + 3 * (cardH + 10) + 10;
        DrawTextEx(gameFont, Ui("МОИ КАРТЫ", "MY MAPS"), new Vector2(32, customY), 22f, 1f, new Color(120, 224, 170, 255));
        if (customMapPaths.Count == 0)
        {
            DrawTextEx(gameFont, Ui("Пока нет сохранённых карт. Создай карту в редакторе и нажми ENTER.", "No saved maps yet. Create one in the editor and press ENTER."),
                new Vector2(32, customY + 32), 16f, 1f, new Color(185,198,224,255));
        }
        else
        {
            int listTop = customY + 32;
            int visible = Math.Max(1, Math.Min(5, (h - listTop - 75) / 48));
            int maxStart = Math.Max(0, customMapPaths.Count - visible);
            customMapScroll = Math.Clamp(customMapScroll, 0, maxStart);
            int wheel = (int)GetMouseWheelMove();
            if (wheel != 0 && GetMouseY() >= listTop - 10) customMapScroll = Math.Clamp(customMapScroll - wheel, 0, maxStart);
            for (int row = 0; row < visible; row++)
            {
                int index = customMapScroll + row;
                if (index >= customMapPaths.Count) break;
                Rectangle card = new(32, listTop + row * 46, w - 64, 40);
                bool hover = CheckCollisionPointRec(GetMousePosition(), card);
                DrawRectangleRounded(card, 0.12f, 5, hover ? new Color(45,95,80,255) : new Color(28,48,48,255));
                DrawTextEx(gameFont, Path.GetFileNameWithoutExtension(customMapPaths[index]), new Vector2(card.X + 14, card.Y + 9), 18f, 1f, Color.White);
                DrawTextEx(gameFont, Ui("МОЯ КАРТА", "CUSTOM MAP"), new Vector2(card.X + card.Width - 145, card.Y + 10), 15f, 1f, new Color(140,210,180,255));
                if (hover && IsMouseButtonPressed(MouseButton.Left)) result = index + 6;
            }
            if (customMapPaths.Count > visible)
                DrawTextEx(gameFont, Ui("Колесо мыши — прокрутка списка", "Mouse wheel - scroll"), new Vector2(32, h - 104), 14f, 1f, new Color(150,165,190,255));
        }

        Rectangle back = new(w - 190, h - 62, 160, 42);
        if (DrawButton(back, Ui("НАЗАД", "BACK"), new Color(100,65,70,255), new Color(150,75,85,255), 18f)) result = -1;
        if (IsKeyPressed(KeyboardKey.Escape)) result = -1;
        EndDrawing();
        return result;
    }
}
