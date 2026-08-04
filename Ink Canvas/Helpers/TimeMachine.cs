using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Ink;
using System.Windows.Input;

namespace Ink_Canvas.Helpers
{
    public sealed class IndexedStrokeSnapshot
    {
        public IndexedStrokeSnapshot(Stroke stroke, int index)
        {
            Stroke = stroke ?? throw new ArgumentNullException(nameof(stroke));
            Index = index;
        }

        public Stroke Stroke { get; }
        public int Index { get; }
    }

    public class TimeMachine
    {
        private readonly List<TimeMachineHistory> _currentStrokeHistory = new List<TimeMachineHistory>();

        private int _currentIndex = -1;

        public delegate void OnUndoStateChange(bool status);

        public event OnUndoStateChange OnUndoStateChanged;

        public delegate void OnRedoStateChange(bool status);

        public event OnRedoStateChange OnRedoStateChanged;

        private void TruncateRedoHistory()
        {
            if (_currentIndex + 1 < _currentStrokeHistory.Count)
            {
                _currentStrokeHistory.RemoveRange(
                    _currentIndex + 1,
                    (_currentStrokeHistory.Count - 1) - _currentIndex);
            }
        }

        public void CommitStrokeUserInputHistory(StrokeCollection stroke)
        {
            TruncateRedoHistory();
            _currentStrokeHistory.Add(new TimeMachineHistory(stroke, TimeMachineHistoryType.UserInput, false));
            _currentIndex = _currentStrokeHistory.Count - 1;
            NotifyUndoRedoState();
        }

        public void CommitStrokeShapeHistory(StrokeCollection strokeToBeReplaced, StrokeCollection generatedStroke)
        {
            TruncateRedoHistory();
            _currentStrokeHistory.Add(new TimeMachineHistory(generatedStroke,
                TimeMachineHistoryType.ShapeRecognition,
                false,
                strokeToBeReplaced));
            _currentIndex = _currentStrokeHistory.Count - 1;
            NotifyUndoRedoState();
        }

        public void CommitStrokeManipulationHistory(Dictionary<Stroke, Tuple<StylusPointCollection, StylusPointCollection>> stylusPointDictionary)
        {
            TruncateRedoHistory();
            _currentStrokeHistory.Add(
                new TimeMachineHistory(stylusPointDictionary,
                    TimeMachineHistoryType.Manipulation));
            _currentIndex = _currentStrokeHistory.Count - 1;
            NotifyUndoRedoState();
        }

        public void CommitStrokeDrawingAttributesHistory(Dictionary<Stroke, Tuple<DrawingAttributes, DrawingAttributes>> drawingAttributes)
        {
            TruncateRedoHistory();
            _currentStrokeHistory.Add(
                new TimeMachineHistory(drawingAttributes,
                    TimeMachineHistoryType.DrawingAttributes));
            _currentIndex = _currentStrokeHistory.Count - 1;
            NotifyUndoRedoState();
        }

        public void CommitStrokeEraseHistory(StrokeCollection stroke, StrokeCollection sourceStroke = null)
        {
            TruncateRedoHistory();
            _currentStrokeHistory.Add(new TimeMachineHistory(stroke, TimeMachineHistoryType.Clear, true, sourceStroke));
            _currentIndex = _currentStrokeHistory.Count - 1;
            NotifyUndoRedoState();
        }

        public void CommitStrokeLassoEraseHistory(IEnumerable<IndexedStrokeSnapshot> strokes)
        {
            if (strokes == null) return;

            List<IndexedStrokeSnapshot> snapshots = strokes
                .Where(item => item != null && item.Stroke != null)
                .OrderBy(item => item.Index)
                .ToList();
            if (snapshots.Count == 0) return;

            TruncateRedoHistory();
            _currentStrokeHistory.Add(new TimeMachineHistory(
                snapshots,
                TimeMachineHistoryType.LassoErase,
                true));
            _currentIndex = _currentStrokeHistory.Count - 1;
            NotifyUndoRedoState();
        }

        /// <summary>
        /// Swaps a stroke inside the most recent user input entry.
        /// Used when a freshly collected stroke is replaced by an effect stroke, so undo/redo
        /// keeps exactly one step instead of recording the discarded original as well.
        /// </summary>
        public bool ReplaceLatestUserInputStroke(Stroke oldStroke, Stroke newStroke)
        {
            if (oldStroke == null || newStroke == null) return false;

            for (int i = _currentStrokeHistory.Count - 1; i >= 0; i--)
            {
                var history = _currentStrokeHistory[i];
                if (history.CommitType != TimeMachineHistoryType.UserInput) continue;
                if (history.CurrentStroke == null || !history.CurrentStroke.Contains(oldStroke)) continue;

                // The stored collection can be the read-only one handed out by
                // StrokeCollectionChangedEventArgs, so rebuild it instead of editing in place.
                var replacement = new StrokeCollection();
                foreach (Stroke stroke in history.CurrentStroke)
                {
                    replacement.Add(ReferenceEquals(stroke, oldStroke) ? newStroke : stroke);
                }
                history.CurrentStroke = replacement;
                return true;
            }
            return false;
        }

        public void ClearStrokeHistory()
        {
            _currentStrokeHistory.Clear();
            _currentIndex = -1;
            NotifyUndoRedoState();
        }

        public TimeMachineHistory Undo()
        {
            if (_currentIndex < 0 || _currentIndex >= _currentStrokeHistory.Count) return null;
            var item = _currentStrokeHistory[_currentIndex];
            item.StrokeHasBeenCleared = !item.StrokeHasBeenCleared;
            _currentIndex--;
            OnUndoStateChanged?.Invoke(_currentIndex > -1);
            OnRedoStateChanged?.Invoke(_currentStrokeHistory.Count - _currentIndex - 1 > 0);
            return item;
        }

        public TimeMachineHistory Redo()
        {
            if (_currentIndex + 1 >= _currentStrokeHistory.Count) return null;
            var item = _currentStrokeHistory[++_currentIndex];
            item.StrokeHasBeenCleared = !item.StrokeHasBeenCleared;
            NotifyUndoRedoState();
            return item;
        }

        public TimeMachineHistory[] ExportTimeMachineHistory()
        {
            TruncateRedoHistory();
            return _currentStrokeHistory.ToArray();
        }

        public bool ImportTimeMachineHistory(TimeMachineHistory[] sourceHistory)
        {
            _currentStrokeHistory.Clear();
            if (sourceHistory != null) _currentStrokeHistory.AddRange(sourceHistory);
            _currentIndex = _currentStrokeHistory.Count - 1;
            NotifyUndoRedoState();
            return true;
        }

        private void NotifyUndoRedoState()
        {
            OnUndoStateChanged?.Invoke(_currentIndex > -1);
            OnRedoStateChanged?.Invoke(_currentStrokeHistory.Count - _currentIndex - 1 > 0);
        }
    }

    public class TimeMachineHistory
    {
        public TimeMachineHistoryType CommitType;
        public bool StrokeHasBeenCleared = false;
        public StrokeCollection CurrentStroke;
        public StrokeCollection ReplacedStroke;
        public List<IndexedStrokeSnapshot> IndexedStrokes;
        //Note: Tuple Value1 is initial value; Value2 is changed value
        public Dictionary<Stroke, Tuple<StylusPointCollection, StylusPointCollection>> StylusPointDictionary;
        public Dictionary<Stroke, Tuple<DrawingAttributes, DrawingAttributes>> DrawingAttributes;

        public TimeMachineHistory(StrokeCollection currentStroke, TimeMachineHistoryType commitType, bool strokeHasBeenCleared)
        {
            CommitType = commitType;
            CurrentStroke = currentStroke;
            StrokeHasBeenCleared = strokeHasBeenCleared;
            ReplacedStroke = null;
        }

        public TimeMachineHistory(StrokeCollection currentStroke, TimeMachineHistoryType commitType, bool strokeHasBeenCleared, StrokeCollection replacedStroke)
        {
            CommitType = commitType;
            CurrentStroke = currentStroke;
            StrokeHasBeenCleared = strokeHasBeenCleared;
            ReplacedStroke = replacedStroke;
        }

        public TimeMachineHistory(Dictionary<Stroke, Tuple<StylusPointCollection, StylusPointCollection>> stylusPointDictionary, TimeMachineHistoryType commitType)
        {
            CommitType = commitType;
            StylusPointDictionary = stylusPointDictionary;
        }

        public TimeMachineHistory(Dictionary<Stroke, Tuple<DrawingAttributes, DrawingAttributes>> drawingAttributes, TimeMachineHistoryType commitType)
        {
            CommitType = commitType;
            DrawingAttributes = drawingAttributes;
        }

        public TimeMachineHistory(List<IndexedStrokeSnapshot> indexedStrokes, TimeMachineHistoryType commitType, bool strokeHasBeenCleared)
        {
            CommitType = commitType;
            IndexedStrokes = indexedStrokes;
            StrokeHasBeenCleared = strokeHasBeenCleared;
        }
    }

    public enum TimeMachineHistoryType
    {
        UserInput,
        ShapeRecognition,
        Clear,
        Manipulation,
        DrawingAttributes,
        LassoErase
    }
}
