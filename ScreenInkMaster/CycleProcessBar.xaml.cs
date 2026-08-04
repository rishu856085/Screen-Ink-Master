using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace ScreenInkMaster.ProcessBars
{
    /// <summary>
    /// Interaction logic for CycleProcessBar1.xaml
    /// </summary>
    public partial class CycleProcessBar : UserControl
    {
        public CycleProcessBar()
        {
            InitializeComponent();
            IsPaused = false;
        }

        public bool IsPaused
        {
            set { SetRingColor(value); }
        }

        private void SetRingColor(bool isPaused)
        {
            if (isPaused)
            {
                myCycleProcessBar.Stroke = new SolidColorBrush(StringToColor("#FF1A71C8"));
            }
            else
            {
                myCycleProcessBar.Stroke = new SolidColorBrush(StringToColor("#FF0067C1"));
            }
        }

        private Color StringToColor(string colorStr)
        {
            Byte[] argb = new Byte[4];
            for (int i = 0; i < 4; i++)
            {
                char[] charArray = colorStr.Substring(i * 2 + 1, 2).ToCharArray();
                //string str = "11";
                Byte b1 = toByte(charArray[0]);
                Byte b2 = toByte(charArray[1]);
                argb[i] = (Byte)(b2 | (b1 << 4));
            }
            return Color.FromArgb(argb[0], argb[1], argb[2], argb[3]);//#FFFFFFFF
        }

        private static byte toByte(char c)
        {
            byte b = (byte)"0123456789ABCDEF".IndexOf(c);
            return b;
        }

        public double CurrentValue
        {
            set { SetValue(value); }
        }

        /// <summary>
        /// Set percentage, input decimal, auto multiply by 100
        /// </summary>
        /// <param name="percentValue"></param>
        private void SetValue(double percentValue)
        {
            /*****************************************
              Square matrix side length 34, half length 17
              Ring radius is 14, so 3 pixels from border
              Ring stroke width 3 pixels
            ******************************************/
            double angel = percentValue * 360; //angle

            double radius = 14; //ring radius

            //start point
            double leftStart = 17;
            double topStart = 3;

            //end point
            double endLeft = 0;
            double endTop = 0;

            if (percentValue == 0) myCycleProcessBar.Visibility = Visibility.Hidden;
            else myCycleProcessBar.Visibility = Visibility.Visible;


            //number display
            lbValue.Content = (percentValue * 100).ToString("0") + "%";

            /***********************************************
            * The ring progress bar uses Path to draw, using trigonometry
            * Ring drawn by angle, divided at 90 degrees for ratio calculation
            ***********************************************/

            bool isLagreCircle = false; //is major arc (greater than 180 degrees)

            //less than 90 degrees
            if (angel <= 90)
            {
                /*****************
                          *
                          *   *
                          * * ra
                   * * * * * * * * *
                          *
                          *
                          *
                ******************/
                double ra = (90 - angel) * Math.PI / 180; //radians
                endLeft = leftStart + Math.Cos(ra) * radius; //cosine x-coordinate
                endTop = topStart + radius - Math.Sin(ra) * radius; //sine y-coordinate
            }

            else if (angel <= 180)
            {
                /*****************
                          *
                          *  
                          * 
                   * * * * * * * * *
                          * * ra
                          *  *
                          *   *
                ******************/

                double ra = (angel - 90) * Math.PI / 180; //radians
                endLeft = leftStart + Math.Cos(ra) * radius; //cosine x-coordinate
                endTop = topStart + radius + Math.Sin(ra) * radius;//sine y-coordinate
            }

            else if (angel <= 270)
            {
                /*****************
                          *
                          *  
                          * 
                   * * * * * * * * *
                        * *
                       *ra*
                      *   *
                ******************/
                isLagreCircle = true; //major arc
                double ra = (angel - 180) * Math.PI / 180;
                endLeft = leftStart - Math.Sin(ra) * radius;
                endTop = topStart + radius + Math.Cos(ra) * radius;
            }

            else if (angel < 360)
            {
                /*****************
                      *   *
                       *  *  
                     ra * * 
                   * * * * * * * * *
                          *
                          *
                          *
                ******************/
                isLagreCircle = true; //major arc
                double ra = (angel - 270) * Math.PI / 180;
                endLeft = leftStart - Math.Cos(ra) * radius;
                endTop = topStart + radius - Math.Sin(ra) * radius;
            }
            else
            {
                isLagreCircle = true; //major arc
                endLeft = leftStart - 0.001; //avoid overlapping with start point to prevent non-ring shape
                endTop = topStart;
            }

            Point arcEndPt = new Point(endLeft, endTop); //end point
            Size arcSize = new Size(radius, radius);
            SweepDirection direction = SweepDirection.Clockwise; //clockwise arc
            //arc
            ArcSegment arcsegment = new ArcSegment(arcEndPt, arcSize, 0, isLagreCircle, direction, true);

            //shape collection
            PathSegmentCollection pathsegmentCollection = new PathSegmentCollection();
            pathsegmentCollection.Add(arcsegment);

            //path figure
            PathFigure pathFigure = new PathFigure();
            pathFigure.StartPoint = new Point(leftStart, topStart); //start point
            pathFigure.Segments = pathsegmentCollection;

            //path figure collection
            PathFigureCollection pathFigureCollection = new PathFigureCollection();
            pathFigureCollection.Add(pathFigure);

            //complex shape
            PathGeometry pathGeometry = new PathGeometry();
            pathGeometry.Figures = pathFigureCollection;

            //assign Data
            myCycleProcessBar.Data = pathGeometry;
            //close the whole ring at 100%
            if (angel == 360)
            {
                myCycleProcessBar.Data = Geometry.Parse(myCycleProcessBar.Data.ToString() + " z");
            }
        }
    }
}