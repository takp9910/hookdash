using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text.Json;
using Raylib_cs;
using static Raylib_cs.Raylib;

namespace DdNetProto;

public class BlockData
{
    public float X { get; set; }
    public float Y { get; set; }
    public float W { get; set; }
    public float H { get; set; }
    public int Type { get; set; }
}

public class MapData
{
    public float SpawnX { get; set; }
    public float SpawnY { get; set; }
    public float GoalX { get; set; }
    public float GoalY { get; set; }
    public float GoalW { get; set; }
    public float GoalH { get; set; }
    public List<BlockData> Blocks { get; set; } = new();
}

static class Program
{
    const int InitialW = 1280;
    const int InitialH = 720;

    // ─── ФИЗИКА ───
    const float GRAV       = 702f / 3600f;
    const float MOVE       = 252f / 60f;
    const float JUMP       = 432f / 60f;
    const float HOOK_RANGE = 460f;
    const float HOOK_PULL  = 1944f / 3600f;
    const float MAX_SPEED  = 780f / 60f;

    // ─── ОРУЖИЕ ───
    const float GUN_RANGE = 800f;
    const float GUN_DELAY = 0.125f;
    const float HAMMER_DELAY = 0.25f;

    const float FixedDt = 1f / 60f;
    const int GridSize = 32;

    const int SOLID = 0;
    const int KILL  = 1;

    enum WeaponType { Hammer, Gun }

    struct Block { public float X, Y, W, H; public int Type; }
    
    struct GameState
    {
        public Vector2 PlayerPos;
        public Vector2 PlayerVel;
        public bool OnGround;
        public int Jumps;
        public bool Hooked;
        public Vector2 HookPos;
        public bool Won;
        public Vector2 CamPos;
        public WeaponType CurrentWeapon;
        public float AttackTimer;
        public float AttackAnim;
        public Vector2 LaserEnd;
        public bool LaserActive;
    }

    enum GameScreen { Menu, Playing, Editor, Paused, Settings }
    static GameScreen currentScreen = GameScreen.Menu;
    static GameScreen previousScreen = GameScreen.Menu;

    static readonly List<Block> blocks = new();
    static Vector2 spawn = new(0, 540);
    static Vector2 goalPos  = new(2960, 320);
    static Vector2 goalSize = new(54, 100);
    
    const float PlayerW = 30f;
    const float PlayerH = 30f;

    static GameState prevState;
    static GameState currState;
    static Vector2 editorCamPos = Vector2.Zero;

    static Font gameFont;
    static bool ownsGameFont;
    static bool hasUnicodeFont;

    static float menuBgTime = 0f;
    static bool isFullscreen = true;

    static void Main()
    {
        // Правильная инициализация фуллскрина
        SetConfigFlags(ConfigFlags.ResizableWindow);
        if (isFullscreen) SetConfigFlags(ConfigFlags.FullscreenMode);
        
        InitWindow(InitialW, InitialH, "Hook Jump — DDNet Style");
        
        // ФИКС: Отключаем закрытие игры по ESC (теперь ESC только открывает меню)
        SetExitKey(KeyboardKey.Null);
        
        SetTargetFPS(144);

        LoadGameFont();
        LoadMapOrCreateDefault("map.json");

        double accumulator = 0.0;
        bool pendingJump = false;
        bool pendingHookPressed = false;
        bool pendingAttack = false;

        while (!WindowShouldClose())
        {
            float frameTime = GetFrameTime();
            menuBgTime += frameTime;

            // Глобальный фуллскрин
            if (IsKeyPressed(KeyboardKey.F11))
            {
                ToggleFullscreen();
                isFullscreen = !isFullscreen;
            }

            switch (currentScreen)
            {
                case GameScreen.Menu:
                    int menuResult = UpdateMainMenu();
                    if (menuResult == 1) { currentScreen = GameScreen.Playing; Respawn(ref currState); prevState = currState; accumulator = 0; }
                    else if (menuResult == 2) { currentScreen = GameScreen.Editor; editorCamPos = new Vector2(-100, 0); }
                    else if (menuResult == 3) { previousScreen = GameScreen.Menu; currentScreen = GameScreen.Settings; }
                    break;

                case GameScreen.Playing:
                    int dir = 0;
                    if (IsKeyDown(KeyboardKey.A) || IsKeyDown(KeyboardKey.Left))  dir -= 1;
                    if (IsKeyDown(KeyboardKey.D) || IsKeyDown(KeyboardKey.Right)) dir += 1;

                    pendingJump |= IsKeyPressed(KeyboardKey.Space) || IsKeyPressed(KeyboardKey.W) || IsKeyPressed(KeyboardKey.Up);
                    pendingHookPressed |= IsMouseButtonPressed(MouseButton.Right);
                    bool hookHeld = IsMouseButtonDown(MouseButton.Right);
                    
                    if (IsMouseButtonDown(MouseButton.Left) && currState.AttackTimer <= 0) pendingAttack = true;

                    if (IsKeyPressed(KeyboardKey.One) || IsKeyPressed(KeyboardKey.Q)) currState.CurrentWeapon = WeaponType.Hammer;
                    if (IsKeyPressed(KeyboardKey.Two) || IsKeyPressed(KeyboardKey.E)) currState.CurrentWeapon = WeaponType.Gun;
                    if (GetMouseWheelMove() > 0) currState.CurrentWeapon = WeaponType.Hammer;
                    if (GetMouseWheelMove() < 0) currState.CurrentWeapon = WeaponType.Gun;

                    // Открытие меню паузы
                    if (IsKeyPressed(KeyboardKey.Escape)) 
                    { 
                        currentScreen = GameScreen.Paused; 
                        continue; 
                    }
                    
                    if (IsKeyPressed(KeyboardKey.R)) { Respawn(ref currState); accumulator = 0; }

                    accumulator += frameTime;
                    if (accumulator > 0.25) accumulator = 0.25;

                    while (accumulator >= FixedDt)
                    {
                        prevState = currState;
                        Update(ref currState, dir, pendingJump, hookHeld, pendingHookPressed, pendingAttack);
                        pendingJump = false;
                        pendingHookPressed = false;
                        pendingAttack = false;
                        accumulator -= FixedDt;
                    }

                    float alpha = (float)(accumulator / FixedDt);
                    BeginDrawing();
                    RenderGame(alpha);
                    EndDrawing();
                    break;

                case GameScreen.Paused:
                    int pauseResult = UpdateDdnetPauseMenu();
                    if (pauseResult == 1) { currentScreen = GameScreen.Playing; accumulator = 0; }
                    else if (pauseResult == 2) { Respawn(ref currState); currentScreen = GameScreen.Playing; accumulator = 0; }
                    else if (pauseResult == 3) { previousScreen = GameScreen.Paused; currentScreen = GameScreen.Settings; }
                    else if (pauseResult == 4) { currentScreen = GameScreen.Menu; }
                    else if (pauseResult == 5) { Environment.Exit(0); }
                    break;
                    
                case GameScreen.Settings:
                    if (UpdateSettingsMenu() == 1) currentScreen = previousScreen;
                    break;

                case GameScreen.Editor:
                    UpdateEditor();
                    break;
            }
        }

        if (ownsGameFont) UnloadFont(gameFont);
        CloseWindow();
    }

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
        DrawTextEx(gameFont, "Игра", new Vector2(20, 10), 20f, 1f, Color.White);
        DrawTextEx(gameFont, "Игроки", new Vector2(100, 10), 20f, 1f, new Color(180, 180, 180, 255));
        DrawTextEx(gameFont, "Информация", new Vector2(220, 10), 20f, 1f, new Color(180, 180, 180, 255));
        DrawTextEx(gameFont, "Настройки", new Vector2(380, 10), 20f, 1f, new Color(180, 180, 180, 255));
        
        string timeStr = "06:16:05";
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
        DrawRectangleRoundedLinesEx(drawRect, 0.3f, 6, 2f, new Color(255, 255, 255, hover ? 100 : 30));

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
        if (DrawButton(fsBtn, fsText, new Color(80, 80, 120, 255), new Color(100, 100, 160, 255), 20f))
        {
            ToggleFullscreen();
            isFullscreen = !isFullscreen;
        }

        Rectangle backBtn = new(cx - 150, cy + 50, 300, 50);
        int result = 0;
        if (DrawButton(backBtn, Ui("НАЗАД", "BACK"), new Color(150, 50, 50, 255), new Color(200, 80, 80, 255), 22f)) result = 1;

        EndDrawing();
        return result;
    }

    // ─── ЛОГИКА ───
    static void Shoot(GameState state, Vector2 mouseWorld)
    {
        Vector2 center = state.PlayerPos + new Vector2(PlayerW / 2, PlayerH / 2);
        Vector2 dir = mouseWorld - center;
        if (dir.LengthSquared() < 1f) return;
        dir = Vector2.Normalize(dir);

        float dist = 0;
        while (dist < GUN_RANGE)
        {
            float cx = center.X + dir.X * dist;
            float cy = center.Y + dir.Y * dist;
            if (PointInSolid(cx, cy)) break;
            dist += 4f;
        }

        state.LaserEnd = center + dir * dist;
        state.LaserActive = true;
        state.AttackTimer = GUN_DELAY;
        state.PlayerVel -= dir * 1.5f;
    }

    static void SwingHammer(ref GameState state, Vector2 mouseWorld)
    {
        Vector2 center = state.PlayerPos + new Vector2(PlayerW / 2, PlayerH / 2);
        Vector2 dir = mouseWorld - center;
        if (dir.LengthSquared() < 1f) return;
        dir = Vector2.Normalize(dir);

        state.AttackTimer = HAMMER_DELAY;
        state.AttackAnim = 1.0f;

        if (!state.OnGround && dir.Y > 0.5f && state.Jumps < 2)
        {
            state.PlayerVel.Y = -JUMP * 0.8f;
            state.Jumps = 2; 
        }
        state.PlayerVel += dir * 2.0f;
    }

    static void Update(ref GameState state, int dir, bool jumpPressed, bool hookHeld, bool hookPressed, bool attack)
    {
        if (state.Won) return;
        if (state.AttackTimer > 0) state.AttackTimer -= FixedDt;
        if (state.AttackAnim > 0) state.AttackAnim -= FixedDt * 4f;

        Vector2 mouseWorld = GetMousePosition() + state.CamPos;

        if (attack && state.AttackTimer <= 0)
        {
            if (state.CurrentWeapon == WeaponType.Gun) Shoot(state, mouseWorld);
            else if (state.CurrentWeapon == WeaponType.Hammer) SwingHammer(ref state, mouseWorld);
        }
        if (state.LaserActive && state.AttackTimer <= 0) state.LaserActive = false;

        if (dir != 0)
        {
            float accel = state.Hooked ? 360f / 3600f : (state.OnGround ? 1296f / 3600f : 792f / 3600f);
            state.PlayerVel.X += dir * accel;
            if (!state.Hooked)
            {
                if (dir > 0 && state.PlayerVel.X > MOVE) state.PlayerVel.X = MathF.Max(MOVE, state.PlayerVel.X - (720f / 3600f));
                if (dir < 0 && state.PlayerVel.X < -MOVE) state.PlayerVel.X = MathF.Min(-MOVE, state.PlayerVel.X + (720f / 3600f));
            }
        }
        else if (!state.Hooked)
        {
            float fr = (state.OnGround ? 1152f : 126f) / 3600f;
            if (MathF.Abs(state.PlayerVel.X) <= fr) state.PlayerVel.X = 0;
            else state.PlayerVel.X -= MathF.Sign(state.PlayerVel.X) * fr;
        }

        if (jumpPressed && state.Jumps < 2)
        {
            state.PlayerVel.Y = -JUMP;
            state.Jumps++;
            state.OnGround = false;
        }

        if (hookPressed)
        {
            Vector2 center = state.PlayerPos + new Vector2(PlayerW / 2, PlayerH / 2);
            Vector2 d = mouseWorld - center;
            if (d.LengthSquared() > 1f)
            {
                d = Vector2.Normalize(d);
                for (float dist = 0; dist <= HOOK_RANGE; dist += 4f)
                {
                    if (PointInSolid(center.X + d.X * dist, center.Y + d.Y * dist))
                    {
                        state.Hooked = true;
                        state.HookPos = new Vector2(center.X + d.X * dist, center.Y + d.Y * dist);
                        break;
                    }
                }
            }
        }
        if (!hookHeld) state.Hooked = false;

        state.PlayerVel.Y += GRAV;

        if (state.Hooked)
        {
            Vector2 center = state.PlayerPos + new Vector2(PlayerW / 2, PlayerH / 2);
            Vector2 toHook = state.HookPos - center;
            float d = toHook.Length();
            if (d > 34f)
            {
                toHook /= d;
                state.PlayerVel.X += toHook.X * HOOK_PULL;
                state.PlayerVel.Y += toHook.Y * HOOK_PULL;
            }
        }

        float sp = state.PlayerVel.Length();
        if (sp > MAX_SPEED) state.PlayerVel *= MAX_SPEED / sp;

        state.PlayerPos.X += state.PlayerVel.X;
        foreach (var b in blocks)
        {
            if (b.Type != SOLID || !Aabb(state.PlayerPos.X, state.PlayerPos.Y, PlayerW, PlayerH, b)) continue;
            if (state.PlayerVel.X > 0)      state.PlayerPos.X = b.X - PlayerW;
            else if (state.PlayerVel.X < 0) state.PlayerPos.X = b.X + b.W;
            state.PlayerVel.X = 0;
        }

        state.PlayerPos.Y += state.PlayerVel.Y;
        state.OnGround = false;
        foreach (var b in blocks)
        {
            if (b.Type != SOLID || !Aabb(state.PlayerPos.X, state.PlayerPos.Y, PlayerW, PlayerH, b)) continue;
            if (state.PlayerVel.Y > 0)      { state.PlayerPos.Y = b.Y - PlayerH; state.OnGround = true; }
            else if (state.PlayerVel.Y < 0) { state.PlayerPos.Y = b.Y + b.H; }
            state.PlayerVel.Y = 0;
        }
        if (state.OnGround) state.Jumps = 0;

        foreach (var b in blocks)
            if (b.Type == KILL && Aabb(state.PlayerPos.X, state.PlayerPos.Y, PlayerW, PlayerH, b)) { Respawn(ref state); return; }
        if (state.PlayerPos.Y > 2200) { Respawn(ref state); return; }

        if (Aabb(state.PlayerPos.X, state.PlayerPos.Y, PlayerW, PlayerH, new Block { X = goalPos.X, Y = goalPos.Y, W = goalSize.X, H = goalSize.Y }))
            state.Won = true;

        float tx = state.PlayerPos.X + PlayerW / 2 - GetScreenWidth()  / 2f;
        float ty = state.PlayerPos.Y + PlayerH / 2 - GetScreenHeight() / 2f;
        float k = MathF.Min(1, 10f / 60f);
        state.CamPos.X += (tx - state.CamPos.X) * k;
        state.CamPos.Y += (ty - state.CamPos.Y) * k;
    }

    static void UpdateEditor()
    {
        float camSpeed = 500f * GetFrameTime();
        if (IsKeyDown(KeyboardKey.A) || IsKeyDown(KeyboardKey.Left))  editorCamPos.X -= camSpeed;
        if (IsKeyDown(KeyboardKey.D) || IsKeyDown(KeyboardKey.Right)) editorCamPos.X += camSpeed;
        if (IsKeyDown(KeyboardKey.W) || IsKeyDown(KeyboardKey.Up))    editorCamPos.Y -= camSpeed;
        if (IsKeyDown(KeyboardKey.S) || IsKeyDown(KeyboardKey.Down))  editorCamPos.Y += camSpeed;

        Vector2 mouseWorld = GetMousePosition() + editorCamPos;
        float snapX = MathF.Floor(mouseWorld.X / GridSize) * GridSize;
        float snapY = MathF.Floor(mouseWorld.Y / GridSize) * GridSize;

        if (IsMouseButtonPressed(MouseButton.Left))
        {
            bool exists = false;
            foreach (var b in blocks)
                if (b.X == snapX && b.Y == snapY && b.W == GridSize && b.H == GridSize) { exists = true; break; }
            if (!exists) blocks.Add(new Block { X = snapX, Y = snapY, W = GridSize, H = GridSize, Type = SOLID });
        }

        if (IsMouseButtonPressed(MouseButton.Right))
            blocks.RemoveAll(b => b.X == snapX && b.Y == snapY && b.W == GridSize && b.H == GridSize);

        if (IsKeyPressed(KeyboardKey.Enter) || IsKeyPressed(KeyboardKey.F1)) { SaveMap("map.json"); currentScreen = GameScreen.Menu; }
        if (IsKeyPressed(KeyboardKey.Escape)) { LoadMapOrCreateDefault("map.json"); currentScreen = GameScreen.Menu; }

        BeginDrawing();
        DrawRectangleGradientV(0, 0, GetScreenWidth(), GetScreenHeight(), new Color(16, 21, 40, 255), new Color(7, 10, 18, 255));

        Camera2D cam = new() {
            Target = new Vector2(editorCamPos.X + GetScreenWidth() / 2f, editorCamPos.Y + GetScreenHeight() / 2f),
            Offset = new Vector2(GetScreenWidth() / 2f, GetScreenHeight() / 2f),
            Zoom = 1f
        };

        BeginMode2D(cam);
        DrawGrid(editorCamPos);
        
        foreach (var b in blocks)
        {
            DrawRectangleRounded(new Rectangle(b.X, b.Y, b.W, b.H), 0.32f, 6, new Color(38, 49, 77, 255));
            DrawRectangleRoundedLinesEx(new Rectangle(b.X, b.Y, b.W, b.H), 0.32f, 6, 2f, new Color(79, 107, 168, 255));
        }

        DrawRectangleLinesEx(new Rectangle(snapX, snapY, GridSize, GridSize), 2f, new Color(120, 200, 255, 255));
        EndMode2D();

        DrawRectangle(0, 0, 420, 140, new Color(0, 0, 0, 180));
        DrawTextEx(gameFont, "РЕДАКТОР КАРТ", new Vector2(16, 14), 24f, 1f, Color.White);
        DrawTextEx(gameFont, "ЛКМ - ставить, ПКМ - удалять", new Vector2(16, 46), 18f, 1f, new Color(185, 198, 224, 255));
        DrawTextEx(gameFont, "WASD - двигать камеру", new Vector2(16, 68), 18f, 1f, new Color(185, 198, 224, 255));
        DrawTextEx(gameFont, "ENTER или F1 - СОХРАНИТЬ", new Vector2(16, 90), 18f, 1f, new Color(75, 224, 138, 255));
        DrawTextEx(gameFont, "ESC - выйти без сохранения", new Vector2(16, 112), 18f, 1f, new Color(214, 58, 92, 255));

        EndDrawing();
    }

    static void SaveMap(string path)
    {
        try
        {
            var map = new MapData { SpawnX = spawn.X, SpawnY = spawn.Y, GoalX = goalPos.X, GoalY = goalPos.Y, GoalW = goalSize.X, GoalH = goalSize.Y, Blocks = new List<BlockData>() };
            foreach (var b in blocks) map.Blocks.Add(new BlockData { X = b.X, Y = b.Y, W = b.W, H = b.H, Type = b.Type });
            File.WriteAllText(path, JsonSerializer.Serialize(map, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex)
        {
            Console.WriteLine("Ошибка сохранения: " + ex.Message);
        }
    }

    static void Respawn(ref GameState state)
    {
        state.PlayerPos = spawn;
        state.PlayerVel = Vector2.Zero;
        state.Jumps = 0;
        state.OnGround = false;
        state.Hooked = false;
        state.Won = false;
        state.CamPos = new Vector2(state.PlayerPos.X + PlayerW / 2 - GetScreenWidth() / 2f, state.PlayerPos.Y + PlayerH / 2 - GetScreenHeight() / 2f);
        state.CurrentWeapon = WeaponType.Hammer;
        state.AttackTimer = 0;
        state.AttackAnim = 0;
        state.LaserActive = false;
        prevState = state; 
    }

    static bool PointInSolid(float x, float y)
    {
        foreach (var b in blocks)
            if (b.Type == SOLID && x >= b.X && x <= b.X + b.W && y >= b.Y && y <= b.Y + b.H) return true;
        return false;
    }

    static bool Aabb(float x, float y, float w, float h, Block b) => x < b.X + b.W && x + w > b.X && y < b.Y + b.H && y + h > b.Y;

    static void LoadMapOrCreateDefault(string path)
    {
        if (!File.Exists(path))
        {
            var defaultMap = new MapData
            {
                SpawnX = 0, SpawnY = 540, GoalX = 2960, GoalY = 320, GoalW = 54, GoalH = 100,
                Blocks = new List<BlockData>
                {
                    new() { X = -2000, Y = 900, W = 9000, H = 700, Type = KILL },
                    new() { X = -300, Y = 600, W = 820, H = 90, Type = SOLID },
                    new() { X = 620, Y = 560, W = 140, H = 22, Type = SOLID },
                    new() { X = 850, Y = 500, W = 140, H = 22, Type = SOLID },
                    new() { X = 1080, Y = 440, W = 140, H = 22, Type = SOLID },
                    new() { X = 1330, Y = 200, W = 26, H = 200, Type = SOLID },
                    new() { X = 1500, Y = 380, W = 180, H = 22, Type = SOLID },
                    new() { X = 1760, Y = 460, W = 140, H = 22, Type = SOLID },
                    new() { X = 1980, Y = 540, W = 140, H = 22, Type = SOLID },
                    new() { X = 2160, Y = 320, W = 26, H = 220, Type = SOLID },
                    new() { X = 2260, Y = 380, W = 160, H = 22, Type = SOLID },
                    new() { X = 2500, Y = 300, W = 160, H = 22, Type = SOLID },
                    new() { X = 2700, Y = 420, W = 420, H = 26, Type = SOLID }
                }
            };
            try {
                File.WriteAllText(path, JsonSerializer.Serialize(defaultMap, new JsonSerializerOptions { WriteIndented = true }));
            } catch {}
        }

        try
        {
            var map = JsonSerializer.Deserialize<MapData>(File.ReadAllText(path));
            if (map != null)
            {
                blocks.Clear();
                spawn = new Vector2(map.SpawnX, map.SpawnY);
                goalPos = new Vector2(map.GoalX, map.GoalY);
                goalSize = new Vector2(map.GoalW, map.GoalH);
                foreach (var b in map.Blocks) blocks.Add(new Block { X = b.X, Y = b.Y, W = b.W, H = b.H, Type = b.Type });
            }
        }
        catch (Exception ex) { Console.WriteLine("Ошибка загрузки: " + ex.Message); }
    }

    static void RenderGame(float alpha)
    {
        Vector2 renderPlayer = Vector2.Lerp(prevState.PlayerPos, currState.PlayerPos, alpha);
        Vector2 renderCam    = Vector2.Lerp(prevState.CamPos, currState.CamPos, alpha);
        Vector2 renderHook   = currState.HookPos;
        if (prevState.Hooked && currState.Hooked) renderHook = Vector2.Lerp(prevState.HookPos, currState.HookPos, alpha);

        DrawRectangleGradientV(0, 0, GetScreenWidth(), GetScreenHeight(), new Color(16, 21, 40, 255), new Color(7, 10, 18, 255));

        Camera2D cam = new()
        {
            Target = new Vector2(renderCam.X + GetScreenWidth() / 2f, renderCam.Y + GetScreenHeight() / 2f),
            Offset = new Vector2(GetScreenWidth() / 2f, GetScreenHeight() / 2f),
            Zoom   = 1f
        };

        BeginMode2D(cam);
        DrawGrid(renderCam);
        DrawBlocks(renderCam);
        DrawGoal();
        if (currState.Hooked) DrawHook(renderPlayer, renderHook);

        if (currState.LaserActive)
        {
            Vector2 center = renderPlayer + new Vector2(PlayerW / 2, PlayerH / 2);
            DrawLineEx(center, currState.LaserEnd, 2f, new Color(255, 60, 60, 255));
            DrawLineEx(center, currState.LaserEnd, 4f, new Color(255, 100, 100, 100));
            DrawCircleV(currState.LaserEnd, 4f, new Color(255, 100, 100, 255));
        }
            
        DrawPlayer(renderPlayer, renderCam);
        EndMode2D();

        DrawHud();
        if (currState.Won) DrawWinOverlay();
    }

    static void LoadGameFont()
    {
        string fontsFolder = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
        string[] fontPaths = { Path.Combine(fontsFolder, "arial.ttf"), Path.Combine(fontsFolder, "segoeui.ttf"), "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf" };
        string fontPath = "";
        foreach (var p in fontPaths) if (File.Exists(p)) { fontPath = p; break; }

        if (string.IsNullOrEmpty(fontPath)) { gameFont = GetFontDefault(); ownsGameFont = false; hasUnicodeFont = false; return; }

        string allChars = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789 /()—.,!?АБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯабвгдеёжзийклмнопрстуфхцчшщъыьэюя";
        int[] codepoints = new int[allChars.Length];
        for (int i = 0; i < allChars.Length; i++) codepoints[i] = allChars[i];

        gameFont = LoadFontEx(fontPath, 32, codepoints, codepoints.Length);
        SetTextureFilter(gameFont.Texture, TextureFilter.Bilinear);
        ownsGameFont = true;
        hasUnicodeFont = true;
    }

    static string Ui(string ru, string en) => hasUnicodeFont ? ru : en;

    static void DrawGrid(Vector2 cam)
    {
        const int gs = 100;
        float left = cam.X - gs, top = cam.Y - gs, right = cam.X + GetScreenWidth() + gs, bottom = cam.Y + GetScreenHeight() + gs;
        int x0 = (int)MathF.Floor(left / gs) * gs, y0 = (int)MathF.Floor(top  / gs) * gs;
        var dot = new Color(120, 160, 255, 20);
        for (int x = x0; x < right; x += gs) for (int y = y0; y < bottom; y += gs) DrawRectangle(x, y, 2, 2, dot);
    }

    static void DrawBlocks(Vector2 cam)
    {
        float left = cam.X - 60, right = cam.X + GetScreenWidth() + 60, top = cam.Y - 60, bottom = cam.Y + GetScreenHeight() + 60;
        var fill = new Color(38, 49, 77, 255);
        var line = new Color(79, 107, 168, 255);
        var hi = new Color(150, 200, 255, 50);

        foreach (var b in blocks)
        {
            if (b.X > right || b.X + b.W < left || b.Y > bottom || b.Y + b.H < top) continue;
            if (b.Type == SOLID)
            {
                var rect = new Rectangle(b.X, b.Y, b.W, b.H);
                float minSize = MathF.Max(1f, MathF.Min(b.W, b.H));
                float r = MathF.Min(0.32f, 7f / minSize);
                DrawRectangleRounded(rect, r, 6, fill);
                DrawRectangleRoundedLinesEx(rect, r, 6, 2f, line);
                DrawRectangle((int)(b.X + 3), (int)(b.Y + 3), (int)MathF.Max(0, b.W - 6), 3, hi);
            }
            else
            {
                DrawRectangle((int)b.X, (int)b.Y, (int)b.W, (int)b.H, new Color(44, 8, 18, 255));
                const int step = 24;
                int sx = (int)MathF.Max(b.X, left - step), ex = (int)MathF.Min(b.X + b.W, right + step);
                var spike = new Color(214, 58, 92, 255);
                for (int x = sx; x < ex; x += step) DrawTriangle(new Vector2(x, b.Y), new Vector2(x + step / 2f, b.Y - 15), new Vector2(x + step, b.Y), spike);
                DrawRectangle((int)b.X, (int)b.Y, (int)b.W, 4, new Color(255, 120, 150, 64));
            }
        }
    }

    static void DrawGoal()
    {
        var center = new Vector2(goalPos.X + goalSize.X / 2, goalPos.Y + goalSize.Y / 2);
        for (int i = 6; i >= 1; i--) DrawCircle((int)center.X, (int)center.Y, 110f * i / 6f, new Color(75, 224, 138, 7 * (7 - i)));
        DrawRectangle((int)(goalPos.X + 9), (int)goalPos.Y, 5, (int)goalSize.Y, new Color(201, 214, 240, 255));
        DrawTriangle(new Vector2(goalPos.X + 14, goalPos.Y + 6), new Vector2(goalPos.X + goalSize.X, goalPos.Y + 28), new Vector2(goalPos.X + 14, goalPos.Y + 50), new Color(75, 224, 138, 255));
    }

    static void DrawHook(Vector2 playerPos, Vector2 hookPos)
    {
        var center = playerPos + new Vector2(PlayerW / 2, PlayerH / 2);
        DrawLineEx(center, hookPos, 3f, new Color(150, 230, 255, 255));
        DrawCircle((int)hookPos.X, (int)hookPos.Y, 7f, new Color(168, 236, 255, 255));
    }

    static void DrawPlayer(Vector2 pos, Vector2 cam)
    {
        var center = pos + new Vector2(PlayerW / 2, PlayerH / 2);
        float r = PlayerW / 2;
        
        for (int i = 3; i >= 1; i--) DrawCircle((int)center.X, (int)center.Y, r + 6 * i, new Color(90, 200, 255, 30 * (4 - i)));
        DrawCircle((int)center.X, (int)center.Y, r, new Color(42, 159, 214, 255));
        DrawCircleLines((int)center.X, (int)center.Y, r, new Color(226, 249, 255, 255));

        Vector2 d = GetMousePosition() + cam - center;
        float a = MathF.Atan2(d.Y, d.X);
        float ex = MathF.Cos(a) * 4, ey = MathF.Sin(a) * 4;
        var eye = new Color(7, 19, 31, 255);
        DrawCircle((int)(center.X - 4 + ex), (int)(center.Y - 3 + ey), 3f, eye);
        DrawCircle((int)(center.X + 4 + ex), (int)(center.Y - 3 + ey), 3f, eye);

        Vector2 weaponDir = Vector2.Normalize(d);
        if (currState.CurrentWeapon == WeaponType.Gun)
        {
            Vector2 gunPos = center + weaponDir * (r + 5);
            DrawCircleV(gunPos, 5f, new Color(80, 80, 80, 255));
            DrawLineEx(center, gunPos, 6f, new Color(80, 80, 80, 255));
        }
        else
        {
            float swingAngle = currState.AttackAnim > 0 ? (currState.AttackAnim * MathF.PI - MathF.PI/2) : 0;
            float wAngle = MathF.Atan2(weaponDir.Y, weaponDir.X) + swingAngle;
            Vector2 hammerPos = center + new Vector2(MathF.Cos(wAngle), MathF.Sin(wAngle)) * (r + 10);
            
            DrawLineEx(center, hammerPos, 6f, new Color(120, 80, 40, 255));
            DrawCircleV(hammerPos, 10f, new Color(180, 180, 180, 255));
        }
    }

    static void DrawHud()
    {
        var c = new Color(185, 198, 224, 255);
        DrawTextEx(gameFont, Ui("A / D  — движение", "A / D  - move"), new Vector2(16, 14), 18f, 1f, c);
        DrawTextEx(gameFont, Ui("Space  — прыжок", "Space  - jump"), new Vector2(16, 36), 18f, 1f, c);
        DrawTextEx(gameFont, Ui("ПКМ    — крюк (УДЕРЖИВАЙ)", "RMB    - hook (HOLD)"), new Vector2(16, 58), 18f, 1f, new Color(120, 200, 255, 255));
        DrawTextEx(gameFont, Ui("ЛКМ    — атака", "LMB    - attack"), new Vector2(16, 80), 18f, 1f, c);
        DrawTextEx(gameFont, Ui("1/2    — смена оружия", "1/2    - switch weapon"), new Vector2(16, 102), 18f, 1f, c);
        DrawTextEx(gameFont, Ui("R      — рестарт", "R      - restart"), new Vector2(16, 124), 18f, 1f, c);
        DrawTextEx(gameFont, Ui("ESC    — пауза", "ESC    - pause"), new Vector2(16, 146), 18f, 1f, c);

        string weaponName = currState.CurrentWeapon == WeaponType.Hammer ? Ui("Молоток", "Hammer") : Ui("Пистолет", "Gun");
        DrawTextEx(gameFont, weaponName, new Vector2(GetScreenWidth() - 150, GetScreenHeight() - 40), 24f, 1f, Color.White);
    }

    static void DrawWinOverlay()
    {
        DrawRectangle(0, 0, GetScreenWidth(), GetScreenHeight(), new Color(6, 9, 16, 200));
        string t = Ui("УРОВЕНЬ ПРОЙДЕН!", "LEVEL COMPLETE!");
        string s = Ui("Нажми R, чтобы пройти заново", "Press R to restart");
        Vector2 tw = MeasureTextEx(gameFont, t, 42f, 2f), sw = MeasureTextEx(gameFont, s, 20f, 2f);
        int cx = GetScreenWidth() / 2, cy = GetScreenHeight() / 2;
        DrawTextEx(gameFont, t, new Vector2(cx - tw.X / 2, cy - 40), 42f, 2f, new Color(234, 243, 255, 255));
        DrawTextEx(gameFont, s, new Vector2(cx - sw.X / 2, cy + 20), 20f, 2f, new Color(143, 165, 201, 255));
    }
}
