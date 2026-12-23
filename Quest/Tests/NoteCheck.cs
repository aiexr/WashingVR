using System;
using System.Linq;
using WashingVR.Core;
using WashingVR.Quest;

namespace WashingVR.Rendering;

public sealed partial class OrbitView
{
    public static void CheckNotes()
    {
        var view = new OrbitView();
        var hold = new TapNote(0,1,NoteKind.Hold,.32);
        var axis = hold.Point(0);
        float Along(Vector3 p) => p.x*axis.X + p.y*axis.Y;
        foreach (float speed in new[] { .45f, 1.25f, 2.4f })
        foreach (double elapsed in new[] { -.25*speed, 0, .16, .32 })
        {
            view.Begin(1,true);
            int start = view.vertices.Count;
            float approach = Math.Clamp(1+(float)elapsed/speed,0,1);
            view.Special(hold,1,approach,elapsed>=0,elapsed,false,speed);
            var points = view.vertices.Skip(start).Select(Along);
            float tail = TapNote.ApproachRadius(1+(float)(elapsed-hold.Duration)/speed);
            if (Math.Abs(points.Min() - (tail-.113f)) > .0001f ||
                Math.Abs(points.Max() - (TapNote.ApproachRadius(approach)+.113f)) > .0001f)
                throw new Exception("Hold head or tail lost lane speed");
        }

        view.Begin(1,true);
        int first = view.vertices.Count;
        view.Note(0,1,1);
        var tap = view.vertices.Skip(first).ToArray();
        view.Begin(1,true);
        view.Special(new TapNote(0,0,NoteKind.Break),1,1,false,0,false,1);
        if (view.vertices.Count - first != tap.Length) throw new Exception("Unexpected break decoration");
        for (int i=0; i<tap.Length; ++i)
        {
            var delta = tap[i] - view.vertices[first+i];
            if (Math.Abs(delta.x)+Math.Abs(delta.y) > .00001f) throw new Exception("Break must use a tap ring");
        }

        var slide = new TapNote(0,1,NoteKind.Slide,1,4,.5);
        view.Begin(1,true);
        view.SlideArrows(slide,1,0,false);
        if (view.vertices.Count != first) throw new Exception("Premature route");
        view.SlideArrows(slide,1,.2,false);
        if (view.vertices.Count <= first) throw new Exception("Missing arrows during wait");
        view.Begin(1,true);
        view.SlideArrows(slide,1,1.5,false,1);
        if (view.vertices.Count != first) throw new Exception("Finished route still visible");
        Console.WriteLine("Hold travel, break rings and slide reveal passed.");
    }
}
