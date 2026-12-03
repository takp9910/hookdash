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
    const int NO_HOOK = 2;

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

    enum GameScreen { Menu, MapSelect, Playing, Editor, Paused, Settings }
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
        SetConfigFlags(ConfigFlags.ResizableWindow);
        InitWindow(InitialW, InitialH, "Hook Jump — DDNet Style");

        // Полный экран без смены разрешения монитора
        if (isFullscreen) ToggleBorderlessWindowed();
        
        // ФИКС: Отключаем закрытие игры по ESC (теперь ESC только открывает меню)
        SetExitKey(KeyboardKey.Null);
        
        SetTargetFPS(144);

        LoadGameFont();
        LoadMapOrCreateDefault("map.json");
        ValidateBuiltInMaps();

        double accumulator = 0.0;
        bool pendingJump = false;
        bool pendingHookPressed = false;
        bool pendingAttack = false;

        while (!WindowShouldClose())
        {
            float frameTime = GetFrameTime();
            menuBgTime += frameTime;

            // Глобальный фуллскрин
            if (IsKeyPressed(KeyboardKey.F11)) SwitchFullscreen();

            switch (currentScreen)
            {
                case GameScreen.Menu:
                    int menuResult = UpdateMainMenu();
                    if (menuResult == 1) { currentScreen = GameScreen.MapSelect; }
                    else if (menuResult == 2) { currentScreen = GameScreen.Editor; editorCamPos = new Vector2(-100, 0); }
                    else if (menuResult == 3) { previousScreen = GameScreen.Menu; currentScreen = GameScreen.Settings; }
                    break;

                case GameScreen.MapSelect:
                    int selectedMap = UpdateMapSelectMenu();
                    if (selectedMap > 0)
                    {
                        string selectedPath = selectedMap <= 5 ? GetMapPath(selectedMap - 1) : customMapPaths[selectedMap - 6];
                        LoadMapOrCreateDefault(selectedPath);
                        Respawn(ref currState);
                        prevState = currState;
                        accumulator = 0;
                        currentScreen = GameScreen.Playing;
                    }
                    else if (selectedMap == -1) currentScreen = GameScreen.Menu;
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

                    // Открытие меню паузы (без continue, чтобы кадр отрисовался и ввод обновился)
                    if (IsKeyPressed(KeyboardKey.Escape)) currentScreen = GameScreen.Paused;
                    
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

    static void SwitchFullscreen()
    {
        ToggleBorderlessWindowed();
        isFullscreen = !isFullscreen;
    }

}
