using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CamMonitoring5
{
    public class MotionDetector
    {
        private byte[] previousGray;
        private readonly HashSet<int> excludedCells =
            new HashSet<int>();

        public int MaxImageChange { get; private set; }

        
        //public int AnalysisWidth { get; set; } = 64;
        //public int AnalysisHeight { get; set; } = 36;
        public int MotionCellSize { get; set; } = 1;
        public int ActThreshold { get; set; } = 50;
        

        public event Action<List<int>, int, int, int> MotionCellsDetected;
        public void SetExcludedCells(IEnumerable<int> cells)
        {
            excludedCells.Clear();

            if (cells == null)
                return;

            foreach (int cell in cells)
                excludedCells.Add(cell);
        }

        private byte[] GetSmallGrayFrame(
            byte[] rgb, int width, int height, int newWidth, int newHeight)
        {
            byte[] gray = new byte[newWidth * newHeight];

            for (int y = 0; y < newHeight; y++)
            {
                int srcY = y * height / newHeight;

                for (int x = 0; x < newWidth; x++)
                {
                    int srcX = x * width / newWidth;
                    int src = (srcY * width + srcX) * 3;

                    byte r = rgb[src];
                    byte g = rgb[src + 1];
                    byte b = rgb[src + 2];

                    gray[y * newWidth + x] =
                        (byte)((77 * r + 150 * g + 29 * b) >> 8);
                }
            }

            return gray;
        }
        private byte[] GetSmallRgbFrame(
                byte[] rgb, int width, int height,
                int newWidth, int newHeight)
        {
            byte[] smallRgb = new byte[newWidth * newHeight * 3];

            for (int y = 0; y < newHeight; y++)
            {
                int y1 = y * height / newHeight;
                int y2 = (y + 1) * height / newHeight;

                for (int x = 0; x < newWidth; x++)
                {
                    int x1 = x * width / newWidth;
                    int x2 = (x + 1) * width / newWidth;

                    long sumR = 0;
                    long sumG = 0;
                    long sumB = 0;
                    int count = 0;

                    for (int sy = y1; sy < y2; sy++)
                    {
                        for (int sx = x1; sx < x2; sx++)
                        {
                            int src = (sy * width + sx) * 3;

                            sumR += rgb[src];
                            sumG += rgb[src + 1];
                            sumB += rgb[src + 2];

                            count++;
                        }
                    }

                    int dst = (y * newWidth + x) * 3;

                    smallRgb[dst] = (byte)(sumR / count);
                    smallRgb[dst + 1] = (byte)(sumG / count);
                    smallRgb[dst + 2] = (byte)(sumB / count);
                }
            }

            return smallRgb;
        }
        //const int MotionCellSize = 4;

        public int analysisWidth = 64;
        public int analysisHeight = 36;
        public int scaleXY = 5;

        private int lastAnalysisWidth;
        private int lastAnalysisHeight;
        bool useSmallColor = true;
        public List<int> ProcessFrame(byte[] rgb, int width, int height)
        {
            if (rgb == null || width <= 0 || height <= 0 ||
                rgb.Length < width * height * 3)
                return new List<int>();

            // The analysis image becomes approximately 1/10 of the original image.
            int newAnalysisWidth = Math.Max(1, (width + 5) / scaleXY);
            int newAnalysisHeight = Math.Max(1, (height + 5) / scaleXY);

            // Reset the reference image if the analysis metrics change.
            if (newAnalysisWidth != lastAnalysisWidth ||
                newAnalysisHeight != lastAnalysisHeight)
            {
                analysisWidth = newAnalysisWidth;
                analysisHeight = newAnalysisHeight;

                lastAnalysisWidth = analysisWidth;
                lastAnalysisHeight = analysisHeight;

                previousGray = null;
                MaxImageChange = 0;
            }

            byte[] smallArr;
            List<int> cells;
            if (useSmallColor)
            {
                smallArr = GetSmallRgbFrame(rgb, width, height, analysisWidth, analysisHeight);
                cells = GetChangedRgbCells(
                        smallArr,
                        analysisWidth,
                        analysisHeight,
                        ActThreshold);
            }
            else
            {
                smallArr = GetSmallGrayFrame(rgb, width, height, analysisWidth, analysisHeight);
                cells = GetChangedCells(
                        smallArr,
                        analysisWidth,
                        analysisHeight,
                        ActThreshold);
            }
            if (cells.Count > 0)
            {
                MotionCellsDetected?.Invoke(
                    cells,
                    analysisWidth,
                    analysisHeight,
                    MotionCellSize);
            }

            return cells;
        }

        private List<int> GetChangedCells(
                byte[] currentGray,
                int width,
                int height,
                int threshold)
        {
            if (previousGray == null ||
                previousGray.Length != currentGray.Length)
            {
                previousGray = (byte[])currentGray.Clone();
                MaxImageChange = 0;
                return new List<int>();
            }

            bool[] changedCells = new bool[width * height];
            int maxChange = 0;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int index = y * width + x;

                    // Each pixel is now its own cell
                    if (excludedCells.Contains(index))
                        continue;

                    int diff = Math.Abs(
                        (int)currentGray[index] - previousGray[index]);

                    if (diff > maxChange)
                        maxChange = diff;

                    if (diff > threshold)
                        changedCells[index] = true;
                }
            }

            MaxImageChange = maxChange;

            Buffer.BlockCopy(
                currentGray, 0,
                previousGray, 0,
                currentGray.Length);

            List<int> result = new List<int>();

            for (int i = 0; i < changedCells.Length; i++)
            {
                if (changedCells[i])
                    result.Add(i);
            }

            return result;
        }
        private byte[] previousRgb;

        private List<int> GetChangedRgbCells(
            byte[] currentRgb,
            int width,
            int height,
            int threshold)
        {
            int expectedLength = width * height * 3;

            if (currentRgb == null ||
                currentRgb.Length != expectedLength)
            {
                return new List<int>();
            }

            if (previousRgb == null ||
                previousRgb.Length != currentRgb.Length)
            {
                previousRgb = (byte[])currentRgb.Clone();
                MaxImageChange = 0;
                return new List<int>();
            }

            List<int> result = new List<int>();
            int maxChange = 0;

            for (int i = 0; i < width * height; i++)
            {
                if (excludedCells.Contains(i))
                    continue;

                int p = i * 3;

                int diffR = Math.Abs(
                    (int)currentRgb[p] - previousRgb[p]);

                int diffG = Math.Abs(
                    (int)currentRgb[p + 1] - previousRgb[p + 1]);

                int diffB = Math.Abs(
                    (int)currentRgb[p + 2] - previousRgb[p + 2]);

                int diff = Math.Max(diffR, Math.Max(diffG, diffB));

                if (diff > maxChange)
                    maxChange = diff;

                if (diff > threshold)
                    result.Add(i);
            }

            MaxImageChange = maxChange;

            Buffer.BlockCopy(
                currentRgb, 0,
                previousRgb, 0,
                currentRgb.Length);

            return result;
        }
        private readonly object decodeLock = new object();

        public bool SetExcludedCell(
             int cellX, int cellY, bool excluded)
        {
            lock (decodeLock)
            {
                int cellsX =
                    (analysisWidth + MotionCellSize - 1)
                    / MotionCellSize;

                int cellsY =
                    (analysisHeight + MotionCellSize - 1)
                    / MotionCellSize;

                if (cellX < 0 || cellX >= cellsX ||
                    cellY < 0 || cellY >= cellsY)
                    return false;

                int index = cellY * cellsX + cellX;

                if (excluded)
                    excludedCells.Add(index);
                else
                    excludedCells.Remove(index);

                return true;
            }
        }

        public void ClearExcludedCells()
        {
            lock (decodeLock)
            {
                excludedCells.Clear();
            }
        }

        public void SaveExcludedCells(string filePath)
        {
            lock (decodeLock)
            {
                int cellSize = MotionCellSize;
                int cellsX =
                    (analysisWidth + cellSize - 1) / cellSize;

                using (StreamWriter sw = new StreamWriter(filePath, false))
                {
                    // Save the grid dimensions.
                    sw.WriteLine($"{analysisWidth},{analysisHeight},{cellSize}");

                    // Save each excluded cell as X,Y.
                    foreach (int index in excludedCells.OrderBy(i => i))
                    {
                        int cellX = index % cellsX;
                        int cellY = index / cellsX;

                        sw.WriteLine($"{cellX},{cellY}");
                    }
                }
            }
        }

        public void LoadExcludedCells(string filePath)
        {
            if (!File.Exists(filePath))
                return;

            lock (decodeLock)
            {
                string[] lines = File.ReadAllLines(filePath);

                if (lines.Length == 0)
                    return;

                string[] header = lines[0].Split(',');

                if (header.Length != 3 ||
                    !int.TryParse(header[0], out int savedWidth) ||
                    !int.TryParse(header[1], out int savedHeight) ||
                    !int.TryParse(header[2], out int savedCellSize) ||
                    savedWidth <= 0 || savedHeight <= 0 ||
                    savedCellSize <= 0)
                    return;

                int savedCellsX =
                    (savedWidth + savedCellSize - 1) / savedCellSize;

                int savedCellsY =
                    (savedHeight + savedCellSize - 1) / savedCellSize;

                int currentCellsX =
                    (analysisWidth + MotionCellSize - 1) / MotionCellSize;

                int currentCellsY =
                    (analysisHeight + MotionCellSize - 1) / MotionCellSize;

                excludedCells.Clear();

                for (int i = 1; i < lines.Length; i++)
                {
                    string[] parts = lines[i].Split(',');

                    if (parts.Length != 2 ||
                        !int.TryParse(parts[0], out int savedX) ||
                        !int.TryParse(parts[1], out int savedY))
                        continue;

                    if (savedX < 0 || savedX >= savedCellsX ||
                        savedY < 0 || savedY >= savedCellsY)
                        continue;

                    // Transfer the cell's relative position to the current grid.
                    int cellX = Math.Min(
                        currentCellsX - 1,
                        (int)((savedX + 0.5) * currentCellsX / savedCellsX));

                    int cellY = Math.Min(
                        currentCellsY - 1,
                        (int)((savedY + 0.5) * currentCellsY / savedCellsY));

                    excludedCells.Add(cellY * currentCellsX + cellX);
                }
            }
        }
        public List<int> GetExcludedCells()
        {
            lock (decodeLock)
            {
                return new List<int>(excludedCells);
            }
        }

    }
}
