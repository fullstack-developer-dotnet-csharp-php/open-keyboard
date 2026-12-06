# Preserve Open Keyboard IME, UI views, Activities, and keymap models under R8
-keep class org.openkeyboard.service.OpenKeyboardService { *; }
-keep class org.openkeyboard.ui.MainActivity { *; }
-keep class org.openkeyboard.ui.KeyboardView { *; }
-keep class org.openkeyboard.model.** { *; }
-keep class org.openkeyboard.engine.** { *; }
-keep class org.openkeyboard.suggestions.** { *; }
-dontwarn org.xmlpull.v1.**
