using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ArrowMaze.Gameplay
{
    // Fits, zooms and pans the camera over a board, and decides whether a touch is a tap or a camera gesture.
    // It reads no input by itself. The owner calls ReadTap once per frame, so one gesture has one handler.
    public sealed class BoardCameraController : MonoBehaviour
    {
        private enum Gesture { Idle, TapCandidate, Panning, Pinching, Suppressed }
        private struct Pointer { public int id; public Vector2 position; public bool began, ended, canceled; }
        private const int LeftMouse=-1, MiddleMouse=-2;

        [SerializeField] private Camera boardCamera;
        [Tooltip("UI area left free for the board. At 1x the whole board fits inside it.")]
        [SerializeField] private RectTransform boardArea;
        [Tooltip("Largest cell at 1x in canvas units, so small boards do not fill Board Area.")]
        [SerializeField, Min(1)] private float maxCellSize=110f;
        [Tooltip("Free space around the board, in cells. Also how far the view can pan past the board edge, half on each side.")]
        [SerializeField, Min(0)] private float boardMargin=1f;
        [Tooltip("Optional. Shown only while the view is zoomed in.")]
        [SerializeField] private GameObject resetButton;
        [Header("Zoom (1 = whole board)")]
        [SerializeField, Min(1)] private float minZoom=1f;
        [SerializeField, Min(1)] private float defaultZoom=1f;
        [SerializeField, Min(1)] private float maxZoom=2.5f;
        [Tooltip("Zooming in stops when this many cells are left across the view, so small boards zoom less than Max Zoom.")]
        [SerializeField, Min(1)] private float minCellsAcross=4.8f;
        [Tooltip("The smallest boards can still zoom this far.")]
        [SerializeField, Min(1)] private float smallBoardMaxZoom=1.25f;
        [Tooltip("Eases mouse wheel and Reset View. Fingers always move the view directly.")]
        [SerializeField] private bool zoomSmoothing=true;
        [SerializeField, Min(.01f)] private float smoothSeconds=.08f;
        [SerializeField] private bool pinchZoom=true;
        [SerializeField] private bool wheelZoom=true;
        [SerializeField, Range(.01f,1)] private float wheelStep=.15f;
        [Header("Pan")]
        [SerializeField] private bool panEnabled=true;
        [Tooltip("Finger travel that turns a tap into a drag. The larger of the two values is used.")]
        [SerializeField, Min(0)] private float dragThresholdPixels=12f;
        [SerializeField, Min(0)] private float dragThresholdInches=.08f;
        [Header("Reset to the whole board")]
        [SerializeField] private bool resetOnNewLevel=true;
        [SerializeField] private bool resetOnRestart=true;

        private readonly List<Pointer> pointers=new();
        private readonly List<RaycastResult> hits=new();
        private readonly Vector3[] corners=new Vector3[4];
        private Gesture gesture;
        private Vector2 board; // size in cells, zero until a board is shown
        private Rect area;     // Board Area in screen pixels
        private Vector2Int screen;
        private float baseSize, zoomLimit, zoom, targetZoom;
        private Vector2 center; // world point in the middle of Board Area
        // A zoom holds this world point at this screen point. The pan limits may push it away for a while.
        private Vector2 heldWorld, heldPosition;
        private bool wheelHolds; // the held point belongs to a wheel zoom in that may go on
        private int firstId, secondId;
        private Vector2 downPosition, downWorld, lastPosition;
        private float lastSpread;
        private bool tapAlive, released;

        public bool IsReady => boardCamera && boardArea;
        public float Zoom => zoom;
        public float UnitsPerPixel => 2*boardCamera.orthographicSize/screen.y;
        private Vector2 BoardCenter => (board-Vector2.one)*.5f;

        public void Show(Vector2Int dimensions,bool restart)
        {
            board=dimensions;
            gesture=Gesture.Suppressed; // a finger still down belongs to the old board
            if(zoom==0 || (restart ? resetOnRestart : resetOnNewLevel))
            {
                zoom=defaultZoom;
                center=BoardCenter;
            }
            targetZoom=zoom;
            wheelHolds=false;
            Fit();
        }

        // Called by the Reset View button.
        public void ResetView()
        {
            targetZoom=minZoom;
            Hold(area.center);
            if(!zoomSmoothing)Place(center,targetZoom);
        }

        public Vector2 WorldToScreen(Vector2 world) => area.center+(world-center)/UnitsPerPixel;
        private Vector2 ScreenToWorld(Vector2 point) => center+(point-area.center)*UnitsPerPixel;

        // The board may reach the side edges of the screen, but never the HUD above or the space below Board Area.
        public bool InView(Vector2 point) =>
            point.y>=area.yMin && point.y<=area.yMax && point.x>=0 && point.x<=screen.x;

        // Returns true on the frame a tap ends. world is the point that was under the finger when it went down.
        public bool ReadTap(bool inputOpen,bool tapsOpen,out Vector2 world)
        {
            world=default;
            if(board==Vector2.zero)return false;
            if(AreaOnScreen()!=area || screen!=new Vector2Int(Screen.width,Screen.height))
            {
                gesture=Gesture.Suppressed;
                Fit();
            }
            Ease();
            ReadPointers();
            bool tapped=Step(inputOpen,tapsOpen,out world);
            if(inputOpen && wheelZoom && gesture==Gesture.Idle && Input.mouseScrollDelta.y!=0)Wheel(Input.mousePosition,Input.mouseScrollDelta.y);
            if(resetButton && resetButton.activeSelf!=targetZoom>minZoom)resetButton.SetActive(targetZoom>minZoom);
            return tapped;
        }

        private void OnApplicationPause(bool paused) => gesture=Gesture.Suppressed;
        private void OnApplicationFocus(bool focused) => gesture=Gesture.Suppressed;

        private void ReadPointers()
        {
            pointers.Clear();
            for(int i=0;i<Input.touchCount;i++)
            {
                var touch=Input.GetTouch(i);
                pointers.Add(new Pointer{id=touch.fingerId,position=touch.position,began=touch.phase==TouchPhase.Began,
                    ended=touch.phase==TouchPhase.Ended,canceled=touch.phase==TouchPhase.Canceled});
            }
            if(pointers.Count>0 || Application.isMobilePlatform)return;
            for(int button=0;button<=2;button+=2)
                if(Input.GetMouseButton(button)||Input.GetMouseButtonUp(button))
                {
                    pointers.Add(new Pointer{id=button==0 ? LeftMouse : MiddleMouse,position=Input.mousePosition,
                        began=Input.GetMouseButtonDown(button),ended=Input.GetMouseButtonUp(button)});
                    return;
                }
        }

        private bool Step(bool inputOpen,bool tapsOpen,out Vector2 world)
        {
            world=default;
            // All fingers went up last frame, so whatever comes now is a new gesture.
            if(released)gesture=Gesture.Idle;
            released=pointers.TrueForAll(p=>p.ended||p.canceled);
            if(pointers.Count==0)return false;
            if(!inputOpen)gesture=Gesture.Suppressed;
            // Suppressed ends only when every finger is up, so the tail of a gesture is never a tap.
            foreach(var p in pointers)if(p.canceled||(p.began && OverUI(p.position)))gesture=Gesture.Suppressed;
            if(gesture==Gesture.Suppressed)return false;

            var first=pointers[0];
            if(gesture==Gesture.Idle)
            {
                if(!first.began){gesture=Gesture.Suppressed;return false;}
                firstId=first.id;
                downPosition=lastPosition=first.position;
                downWorld=ScreenToWorld(first.position);
                tapAlive=InView(first.position);
                gesture=first.id==MiddleMouse ? Gesture.Panning : Gesture.TapCandidate;
            }
            tapAlive&=tapsOpen;

            if(gesture!=Gesture.Pinching && pointers.Count>1)
            {
                gesture=Gesture.Pinching;
                firstId=first.id;secondId=pointers[1].id;
                Measure(first.position,pointers[1].position);
                Hold(lastPosition);
                return false;
            }
            if(gesture==Gesture.Pinching)
            {
                int a=pointers.FindIndex(p=>p.id==firstId && !p.ended),b=pointers.FindIndex(p=>p.id==secondId && !p.ended);
                if(a<0||b<0){gesture=Gesture.Suppressed;return false;}
                float spread=lastSpread;
                Measure(pointers[a].position,pointers[b].position);
                if(panEnabled)heldPosition=lastPosition;
                ZoomHeld(pinchZoom ? zoom*lastSpread/spread : zoom);
                targetZoom=zoom;
                return false;
            }

            if(first.id!=firstId){gesture=Gesture.Suppressed;return false;}
            if(gesture==Gesture.Panning)
            {
                // The view follows the finger at once and drops any zoom still easing.
                targetZoom=zoom;
                wheelHolds=false;
                if(panEnabled)Place(center+(lastPosition-first.position)*UnitsPerPixel,zoom);
                lastPosition=first.position;
                return false;
            }
            float threshold=Mathf.Max(dragThresholdPixels,Screen.dpi*dragThresholdInches);
            if((first.position-downPosition).sqrMagnitude>threshold*threshold)
            {
                gesture=Gesture.Panning;
                lastPosition=first.position;
                return false;
            }
            if(!first.ended || !tapAlive || OverUI(first.position))return false;
            world=downWorld;
            return true;
        }

        private void Measure(Vector2 a,Vector2 b)
        {
            lastPosition=(a+b)*.5f;
            lastSpread=Mathf.Max(1,Vector2.Distance(a,b));
        }

        private void Wheel(Vector2 position,float delta)
        {
            if(!InView(position)||OverUI(position))return;
            // Notches in a row over one spot keep one world point, even while that axis is still centered.
            if(!wheelHolds || delta<0 || position!=heldPosition)Hold(position);
            wheelHolds=delta>0;
            targetZoom=ClampZoom(targetZoom*Mathf.Pow(1+wheelStep,delta));
            if(!zoomSmoothing)ZoomHeld(targetZoom);
        }

        private void Ease()
        {
            if(zoom==targetZoom)return;
            float next=Mathf.Lerp(zoom,targetZoom,1-Mathf.Exp(-Time.unscaledDeltaTime/smoothSeconds));
            ZoomHeld(Mathf.Abs(next-targetZoom)<.002f ? targetZoom : next);
        }

        private void Hold(Vector2 position)
        {
            heldPosition=position;
            heldWorld=ScreenToWorld(position);
            wheelHolds=false;
        }

        private void ZoomHeld(float newZoom)
        {
            newZoom=ClampZoom(newZoom);
            Place(heldWorld-(heldPosition-area.center)*(UnitsPerPixel*zoom/newZoom),newZoom);
        }

        private float ClampZoom(float value) => Mathf.Clamp(value,minZoom,zoomLimit);

        // The canvas is an overlay, so its world corners are screen pixels.
        private Rect AreaOnScreen()
        {
            boardArea.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x,corners[0].y,corners[2].x,corners[2].y);
        }

        private void Fit()
        {
            area=AreaOnScreen();
            screen=new Vector2Int(Screen.width,Screen.height);
            boardCamera.orthographic=true;
            var shown=board+Vector2.one*boardMargin;
            baseSize=screen.y*.5f*Mathf.Max(shown.x/Mathf.Max(1,area.width),shown.y/Mathf.Max(1,area.height),1/(maxCellSize*boardArea.lossyScale.x));
            float cellsAcross=shown.x; // at 1x
            // Keep the configured cap through 16 cells. Larger boards can show about eight cells across.
            float cap=Mathf.Min(5f,Mathf.Max(maxZoom,cellsAcross/8f));
            if(Mathf.Max(board.x,board.y)<=16)cap=Mathf.Min(5f,maxZoom);
            zoomLimit=Mathf.Clamp(Mathf.Max(cellsAcross/minCellsAcross,smallBoardMaxZoom),minZoom,cap);
            targetZoom=ClampZoom(targetZoom);
            Place(center,ClampZoom(zoom));
        }

        private void Place(Vector2 wanted,float factor)
        {
            zoom=factor;
            boardCamera.orthographicSize=baseSize/zoom;
            // Half the board that does not fit in Board Area. Zero centers that axis, and at 1x both are zero.
            var play=Vector2.Max(Vector2.zero,board+Vector2.one*boardMargin-area.size*UnitsPerPixel)*.5f;
            center=Vector2.Max(BoardCenter-play,Vector2.Min(BoardCenter+play,wanted));
            var position=center-(area.center-(Vector2)screen*.5f)*UnitsPerPixel;
            boardCamera.transform.position=new Vector3(position.x,position.y,-10);
        }

        private bool OverUI(Vector2 position)
        {
            var events=EventSystem.current;
            if(!events)return false;
            events.RaycastAll(new PointerEventData(events){position=position},hits);
            return hits.Count>0;
        }
    }
}
