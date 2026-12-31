using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

partial class Editor
{
    // The dimmer has an actual hole in it, so each step shows the live editor.
    sealed class EditorTour : Form
    {
        readonly Editor editor;
        readonly Form shade;
        readonly List<Step> steps=new List<Step>();
        readonly Panel card;
        readonly Label progress,title,description;
        readonly Command back,next;
        int index;
        Rectangle highlight;
        Point[] pointer;

        sealed class Step
        {
            public Rectangle Target;
            public string Title,Description;
        }

        public EditorTour(Editor editor)
        {
            this.editor=editor;
            Text="TimeLoom tour";
            Font=Theme.Regular;
            StartPosition=FormStartPosition.Manual;
            FormBorderStyle=FormBorderStyle.None;
            ShowInTaskbar=false;
            AutoScaleMode=AutoScaleMode.None;
            Bounds=editor.RectangleToScreen(editor.ClientRectangle);
            DoubleBuffered=true;
            BackColor=TransparencyKey=Color.Magenta;
            shade=new Form {
                FormBorderStyle=FormBorderStyle.None, ShowInTaskbar=false,
                StartPosition=FormStartPosition.Manual, Bounds=Bounds,
                BackColor=Color.FromArgb(7,11,14), Opacity=0.73
            };
            card=new Panel { Width=382, BackColor=Theme.Panel, ForeColor=Theme.Text };
            card.Paint+=(s,e)=>Theme.Fill(e.Graphics,Theme.Mint,0,0,card.Width,2);
            Controls.Add(card);
            progress=Caption(card,"",18,11,260,true);
            progress.Font=Theme.Heading;
            progress.ForeColor=Theme.Mint;
            var close=Btn(card,"",339,8,32,Close,false,"\uE711");
            close.AccessibleName="Close tour";
            close.Subtle=true;
            CancelButton=close;
            title=Caption(card,"",18,40,346,true);
            title.Font=Theme.Title;
            title.Height=30;
            description=Caption(card,"",18,76,346);
            description.AutoEllipsis=false;
            description.TextAlign=ContentAlignment.TopLeft;
            back=Btn(card,"Back",184,0,82,()=>MoveBy(-1));
            next=Btn(card,"Next",274,0,90,()=>MoveBy(1),true);
            AcceptButton=next;
            var exit=Btn(card,"End tour",10,0,92,Close);
            exit.Subtle=true;
            card.SizeChanged+=(s,e)=>exit.Top=card.Height-46;
        }

        public void Add(Control first,Control last,string heading,string text)
        {
            var bounds=Rectangle.Union(first.RectangleToScreen(first.ClientRectangle),
                                       last.RectangleToScreen(last.ClientRectangle));
            Add(editor,editor.RectangleToClient(bounds),heading,text);
        }

        public void Add(Control control,Rectangle area,string heading,string text)
        {
            var target=editor.RectangleToClient(control.RectangleToScreen(area));
            target.Inflate(4,4);
            var limit=ClientRectangle;
            limit.Inflate(-2,-2);
            steps.Add(new Step { Target=Rectangle.Intersect(limit,target), Title=heading, Description=text });
        }

        public void Run()
        {
            ShowStep();
            shade.Show(editor);
            try { ShowDialog(shade); }
            finally { shade.Close(); }
        }

        protected override void Dispose(bool disposing)
        {
            if(disposing && shade!=null) shade.Dispose();
            base.Dispose(disposing);
        }

        protected override bool ProcessCmdKey(ref Message msg,Keys key)
        {
            if(key==Keys.Left || key==Keys.Right)
            {
                MoveBy(key==Keys.Left ? -1 : 1);
                return true;
            }
            return base.ProcessCmdKey(ref msg,key);
        }

        void MoveBy(int direction)
        {
            if(index+direction<0) return;
            if(index+direction>=steps.Count) { Close(); return; }
            index+=direction;
            ShowStep();
            next.Focus();
        }

        void ShowStep()
        {
            var step=steps[index];
            highlight=step.Target;
            var mask=new Region(ClientRectangle);
            mask.Exclude(highlight);
            shade.Region=mask;
            progress.Text="EDITOR TOUR     "+(index+1)+" / "+steps.Count;
            title.Text=step.Title;
            description.Text=step.Description;
            description.Height=TextRenderer.MeasureText(description.Text,description.Font,
                new Size(description.Width-8,1000),TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height+6;
            card.Height=description.Bottom+62;
            back.Top=next.Top=card.Height-46;
            back.Enabled=index>0;
            next.Text=index==steps.Count-1 ? "Done" : "Next";
            PositionCard();
            Invalidate();
        }

        static int Within(int value,int low,int high)
        {
            return Math.Max(low,Math.Min(high,value));
        }

        void PositionCard()
        {
            const int gap=19;
            int centerX=highlight.Left+highlight.Width/2;
            int centerY=highlight.Top+highlight.Height/2;
            bool below=highlight.Bottom+gap+card.Height<=Height-8;
            bool above=highlight.Top-gap-card.Height>=8;
            if(below || above)
            {
                int x=Within(centerX-card.Width/2,10,Width-card.Width-10);
                int y=below ? highlight.Bottom+gap : highlight.Top-gap-card.Height;
                card.Location=new Point(x,y);
                int baseY=below ? card.Top : card.Bottom-1;
                int anchor=Within(centerX,card.Left+14,card.Right-14);
                pointer=new[]{new Point(anchor-8,baseY),new Point(anchor+8,baseY),
                    new Point(anchor,baseY+(below ? -10 : 10))};
            }
            else
            {
                bool right=highlight.Right+gap+card.Width<=Width-8;
                int x=right ? highlight.Right+gap : highlight.Left-gap-card.Width;
                int y=Within(centerY-card.Height/2,10,Height-card.Height-10);
                card.Location=new Point(x,y);
                int baseX=right ? card.Left : card.Right-1;
                int anchor=Within(centerY,card.Top+14,card.Bottom-14);
                pointer=new[]{new Point(baseX,anchor-8),new Point(baseX,anchor+8),
                    new Point(baseX+(right ? -10 : 10),anchor)};
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            using(var border=new Pen(Theme.Mint,2))
            using(var brush=new SolidBrush(Theme.Mint))
            {
                e.Graphics.DrawRectangle(border,highlight);
                e.Graphics.FillPolygon(brush,pointer);
            }
        }
    }
}
