using Microsoft.Xna.Framework.Input;

namespace Lightrealm.Input
{
    class GameInput
    {
        KeyboardState previousState;
        KeyboardState currentState;

        public GameInput()
        {
            previousState = Keyboard.GetState();
            currentState = Keyboard.GetState();
        }

        public void Update()
        {
            previousState = currentState;
            currentState = Keyboard.GetState();
        }

        // several game updates can happen while a key is pressed
        public bool IsKeyDown(Keys key) { return currentState.IsKeyDown(key); }
        public bool IsKeyUp(Keys key) { return currentState.IsKeyUp(key); }

        // For things like menu keys
        public bool WasKeyPressed(Keys key) { return currentState.IsKeyDown(key) && previousState.IsKeyUp(key); }

    }
}
