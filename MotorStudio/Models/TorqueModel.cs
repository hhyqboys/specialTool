using Serilog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Data;
using System.Windows.Shapes;

namespace Sumarte.MotorStudio.Models
{
    public struct MTPA
    {
        public double torgue;
        public double radius;
        public double iq;
        public double id;
    }

    public class TorqueModel
    {
        /// <summary>
        /// 
        /// </summary>
        public double Step { get; set; } = 0.5;

        /// <summary>
        /// 扭矩容差
        /// </summary>
        public double Tolerance { get; set; } = 0.25;

        /// <summary>
        /// Maximum Index of IQ Data
        /// </summary>
        public int IqMaxIndex { get; set; } = 0;
        /// <summary>
        /// Maximum Index of ID Data
        /// </summary>
        public int IdMaxIndex { get; set; } = 0;
        /// <summary>
        /// 
        /// </summary>
        public double IqMax { get; set; } = 80;

        /// <summary>
        /// 
        /// </summary>
        public double IdMin { get; set; } = -30;

        /// <summary>
        /// 
        /// </summary>
        public double RefIq { get; set; } = 0.5;

        /// <summary>
        /// 
        /// </summary>
        public double RefId { get; set; } = 0;

        /// <summary>
        /// 
        /// </summary>
        public double[][]? Torque { get; set; } = null;

        /// <summary>
        /// 
        /// </summary>
        public class TorqueMap
        {
            /// <summary>
            /// 
            /// </summary>
            public double Iq { get; set; } = 0;

            /// <summary>
            /// 
            /// </summary>
            public double Id { get; set; } = 0;

            /// <summary>
            /// 
            /// </summary>
            public double Torque { get; set; } = 0;

            /// <summary>
            /// 
            /// </summary>
            public double RefIq { get; set; } = 0;

            /// <summary>
            /// 
            /// </summary>
            public double RefId { get; set; } = 0;
        }

        /// <summary>
        /// 
        /// </summary>
        public TorqueMap[]? TorqueMaps { get; set; } = null;
        public double Ke { get; set; } = 13.2;
        public double Ld { get; set; } = 115;
        public double Lq { get; set; } = 290;

        /// <summary>
        /// 
        /// </summary>
        public TorqueModel()
        {
            InitBuffer();
        }

        /// <summary>
        /// 
        /// </summary>
        public void InitBuffer()
        {
            int col = (int)Math.Ceiling(IqMax / Step) + 1;
            int row = (int)Math.Ceiling((-IdMin) / Step) + 1;
            IqMaxIndex = col;
            IdMaxIndex = row;
            Torque = new double[row][];

            for (int i = 0; i < row; i++)
            {
                Torque[i] = new double[col];
            }

            TorqueMaps = new TorqueMap[col * row];
            for (int i = 0; i < TorqueMaps.Length; i++)
            {
                TorqueMaps[i] = new TorqueMap();
            }
        }

        /// <summary>
        /// 
        /// </summary>
        public void ExpandBuffer()
        {
            if (Torque == null || TorqueMaps == null)
            {
                InitBuffer();
                return;
            }

            int newCol = (int)Math.Ceiling(IqMax / Step) + 1;
            int newRow = (int)Math.Ceiling((-IdMin) / Step) + 1;
            int oldCol = Torque[0].Length;
            int oldRow = Torque.Length;


            double[][] torque = new double[newRow][];
            for (int i = 0; i < newRow; i++)
                torque[i] = new double[newCol];

            TorqueMap[] torqueMaps = new TorqueMap[newRow * newCol];
            for (int i = 0; i < torqueMaps.Length; i++)
                torqueMaps[i] = new TorqueMap();

            int minRow = Math.Min(newRow, oldRow);
            int minCol = Math.Min(newCol, oldCol);
            for (int i = 0; i < minRow; i++)
            {
                for (int j = 0; j < minCol; j++)
                {
                    torque[i][j] = Torque[i][j];
                }
            }

            for (int i = 0; i < minRow; i++)
            {
                for (int j = 0; j < minCol; j++)
                {
                    torqueMaps[i * newCol + j] = TorqueMaps[i * oldCol + j];
                }
            }

            Torque = torque;
            TorqueMaps = torqueMaps;
            IqMaxIndex = newCol;
            IdMaxIndex = newRow;
        }

        /// <summary>
        /// 从文件加载
        /// </summary>
        /// <param name="filePath"></param>
        /// <returns></returns>
        public bool Parse(string filePath)
        {
            try
            {
                string? line;
                using (StreamReader sr = new StreamReader(filePath))
                {
                    /* Read the first line */
                    line = sr.ReadLine();
                    if (line == null)
                    {
                        return false;
                    }
                    var param = line.Split(',').Chunk(2).ToDictionary(x => x[0], x => double.Parse(x[1]));
                    this.RefIq = param["RefIq"];
                    this.RefId = param["RefId"];
                    this.Step = param["Step"];
                    this.IqMax = param["IqMax"];
                    this.IdMin = param["IdMin"];
                    if (IqMax == 0.0 || IdMin == 0.0)
                    {
                        return false;
                    }

                    if (RefIq == IqMax)
                        RefIq = 0.0;
                    if (RefId == IdMin)
                        RefId = 0.0;

                    sr.ReadLine();

                    /* Read the horizontal axis */
                    sr.ReadLine();

                    int col = (int)Math.Ceiling(IqMax / Step) + 1;
                    int row = (int)Math.Ceiling((-IdMin) / Step) + 1;
                    IqMaxIndex = col;
                    IdMaxIndex = row;
                    Torque = new double[row][];

                    for (int i = 0; i < row; i++)
                    {
                        line = sr.ReadLine();
                        if (line == null)
                        {
                            InitBuffer();
                            Log.Error("Read file error");
                            return false;
                        }

                        Torque[i] = new double[col];
                        string[] parts = line.Split(',');
                        if (col != parts.Length - 1)
                        {
                            InitBuffer();
                            Log.Error("File parsing error");
                            return false;
                        }

                        for (int j = 1; j < parts.Length; j++)
                        {
                            Torque[i][j - 1] = double.Parse(parts[j]);
                        }
                    }

                    sr.ReadLine();
                    sr.ReadLine();

                    TorqueMaps = new TorqueMap[row * col];
                    for (int i = 0; i < TorqueMaps.Length; i++)
                    {
                        TorqueMaps[i] = new TorqueMap();

                        line = sr.ReadLine();
                        if (line == null)
                        {
                            InitBuffer();
                            Log.Error("Read file error");
                            return false;
                        }

                        string[] parts = line.Split(',');
                        if (parts.Length < 5)
                        {
                            InitBuffer();
                            Log.Error("Read file error");
                            return false;
                        }

                        TorqueMaps[i].Iq = double.Parse(parts[0]);
                        TorqueMaps[i].Id = double.Parse(parts[1]);
                        TorqueMaps[i].Torque = double.Parse(parts[2]);
                        TorqueMaps[i].RefIq = double.Parse(parts[3]);
                        TorqueMaps[i].RefId = double.Parse(parts[4]);
                    }

                    return true;
                }
            }
            catch { }

            return false;
        }

        /// <summary>
        /// 从文件加载合并
        /// </summary>
        /// <param name="filePath"></param>
        /// <returns></returns>
        public bool Merge(string filePath, double StartRefIq, double EndRefIq, double StartRefId, double EndRefId)
        {
            try
            {
                if (Torque == null || TorqueMaps == null)
                {
                    return false;
                }

                string? line;
                using (StreamReader sr = new StreamReader(filePath))
                {
                    /* Read the first line */
                    line = sr.ReadLine();
                    if (line == null)
                    {
                        return false;
                    }
                    var param = line.Split(',').Chunk(2).ToDictionary(x => x[0], x => double.Parse(x[1]));
                    double refIq = param["RefIq"];
                    double refId = param["RefId"];
                    double step = param["Step"];
                    double iqMax = param["IqMax"];
                    double idMin = param["IdMin"];
                    if (iqMax == 0.0 || idMin == 0.0)
                    {
                        return false;
                    }
                    if (StartRefIq < 0.0 || EndRefIq < 0.0 || EndRefIq > iqMax || StartRefIq > EndRefIq
                        || StartRefId > 0.0 || EndRefId > 0.0 || EndRefId < idMin || StartRefId < EndRefId)
                    {
                        return false;
                    }
                    if (step != Step || EndRefIq > IqMax || EndRefId < IdMin)
                    {
                        return false;
                    }

                    sr.ReadLine();

                    /* Read the horizontal axis */
                    sr.ReadLine();

                    int col = (int)Math.Ceiling(iqMax / step) + 1;
                    int row = (int)Math.Ceiling((-idMin) / step) + 1;

                    for (int i = 0; i < row; i++)
                    {
                        refId = -i * step;

                        line = sr.ReadLine();
                        if (line == null)
                        {
                            InitBuffer();
                            Log.Error("Read file error");
                            return false;
                        }

                        string[] parts = line.Split(',');
                        if (col != parts.Length - 1)
                        {
                            InitBuffer();
                            Log.Error("File parsing error");
                            return false;
                        }

                        for (int j = 1; j < parts.Length; j++)
                        {
                            refIq = (j - 1) * step;

                            if (refIq >= StartRefIq && refIq <= EndRefIq
                                && refId <= StartRefId && refId >= EndRefId)
                            {
                                Torque[i][j - 1] = double.Parse(parts[j]);
                            }
                        }
                    }

                    sr.ReadLine();
                    sr.ReadLine();

                    for (int i = 0; i < row; i++)
                    {
                        for (int j = 0; j < col; j++)
                        {
                            line = sr.ReadLine();
                            if (line == null)
                            {
                                InitBuffer();
                                Log.Error("Read file error");
                                return false;
                            }

                            string[] parts = line.Split(',');
                            if (parts.Length < 5)
                            {
                                InitBuffer();
                                Log.Error("Read file error");
                                return false;
                            }

                            refIq = double.Parse(parts[3]);
                            refId = double.Parse(parts[4]);

                            if (refIq >= StartRefIq && refIq <= EndRefIq
                                    && refId <= StartRefId && refId >= EndRefId)
                            {
                                TorqueMaps[i * IqMaxIndex + j].Iq = double.Parse(parts[0]);
                                TorqueMaps[i * IqMaxIndex + j].Id = double.Parse(parts[1]);
                                TorqueMaps[i * IqMaxIndex + j].Torque = double.Parse(parts[2]);
                                TorqueMaps[i * IqMaxIndex + j].RefIq = refIq;
                                TorqueMaps[i * IqMaxIndex + j].RefId = refId;
                            }
                        }
                    }

                    return true;
                }
            }
            catch { }

            return false;
        }

        /// <summary>
        /// 保存到文件
        /// </summary>
        /// <param name="filePath"></param>
        /// <returns></returns>
        public bool Save(string filePath)
        {
            try
            {
                using (var writer = new StreamWriter(filePath, append: false))
                {
                    writer.WriteLine($"RefIq,{RefIq},RefId,{RefId},Step,{Step},IqMax,{IqMax},IdMin,{IdMin}");
                    writer.WriteLine();

                    if (Torque == null)
                        return false;

                    /* Write the horizontal axis */
                    writer.Write(",");
                    for (int i = 0; i < Torque[0].Length; i++)
                    {
                        writer.Write($"{(i * Step):F2}");
                        if (i < Torque[0].Length - 1)
                            writer.Write(",");
                    }
                    writer.WriteLine();

                    for (int i = 0; i < Torque.Length; i++)
                    {
                        /* Write the vertical axis */
                        writer.Write($"{((-i) * Step):F2},");

                        for (int j = 0; j < Torque[i].Length; j++)
                        {
                            writer.Write($"{Torque[i][j]}");

                            if (j < Torque[i].Length - 1)
                                writer.Write(",");
                        }
                        writer.WriteLine();
                    }

                    writer.WriteLine();

                    if (TorqueMaps == null)
                        return false;
                    writer.WriteLine("Iq,Id,Torque,RefIq,RefId");
                    for (int i = 0; i < TorqueMaps.Length; i++)
                    {
                        writer.WriteLine($"{TorqueMaps[i].Iq:F2},{TorqueMaps[i].Id:F2},{TorqueMaps[i].Torque:F2},{TorqueMaps[i].RefIq:F2},{TorqueMaps[i].RefId:F2}");
                    }

                    return true;
                }
            }
            catch { }

            return false;
        }

        /// <summary>
        /// 
        /// </summary>
        /// <param name="filePath"></param>
        /// <returns></returns>
        public bool Export(string filePath)
        {
            double torqueMax = 0.0;
            TorqueMap map = new TorqueMap();
            double temp;
            bool is_find;

            try
            {
                if (TorqueMaps == null)
                    return false;

                using (var writer = new StreamWriter(filePath, append: false))
                {
                    writer.WriteLine("Iq,Id,Torque,RefIq,RefId");

                    /* Torque less than 0 */
                    temp = 9999999.0;
                    is_find = false;
                    for (int i = 0; i < TorqueMaps.Length; i++)
                    {
                        /* Find the maximum torque */
                        if (TorqueMaps[i].Torque > torqueMax)
                        {
                            torqueMax = TorqueMaps[i].Torque;
                        }

                        if (TorqueMaps[i].Torque < 0.0)
                        {
                            if (TorqueMaps[i].Iq == 0.0 && TorqueMaps[i].Id == 0.0)
                            {
                                continue;
                            }

                            //double current = Math.Sqrt(TorqueMaps[i].Iq * TorqueMaps[i].Iq + TorqueMaps[i].Id * TorqueMaps[i].Id);
                            double current = TorqueMaps[i].Iq * TorqueMaps[i].Iq + TorqueMaps[i].Id * TorqueMaps[i].Id;

                            double value = current / TorqueMaps[i].Torque;
                            if (temp > value)
                            {
                                temp = value;
                                map.Iq = TorqueMaps[i].Iq;
                                map.Id = TorqueMaps[i].Id;
                                map.Torque = TorqueMaps[i].Torque;
                                map.RefIq = TorqueMaps[i].RefIq;
                                map.RefId = TorqueMaps[i].RefId;
                                is_find = true;
                            }
                        }
                    }
                    if (is_find)
                        writer.WriteLine($"{map.Iq:F2},{map.Id:F2},{map.Torque:F2},{map.RefIq:F2},{map.RefId:F2}");

                    /* Torque equals 0 */
                    temp = 9999999.0;
                    is_find = false;
                    for (int i = 0; i < TorqueMaps.Length; i++)
                    {
                        if (TorqueMaps[i].Torque == 0.0)
                        {
                            if (TorqueMaps[i].Iq == 0.0 && TorqueMaps[i].Id == 0.0)
                            {
                                continue;
                            }

                            //double current = Math.Sqrt(TorqueMaps[i].Iq * TorqueMaps[i].Iq + TorqueMaps[i].Id * TorqueMaps[i].Id);
                            double current = TorqueMaps[i].Iq * TorqueMaps[i].Iq + TorqueMaps[i].Id * TorqueMaps[i].Id;

                            if (temp > current)
                            {
                                temp = current;
                                map.Iq = TorqueMaps[i].Iq;
                                map.Id = TorqueMaps[i].Id;
                                map.Torque = TorqueMaps[i].Torque;
                                map.RefIq = TorqueMaps[i].RefIq;
                                map.RefId = TorqueMaps[i].RefId;
                                is_find = true;
                            }
                        }
                    }
                    if (is_find)
                        writer.WriteLine($"{map.Iq:F2},{map.Id:F2},{map.Torque:F2},{map.RefIq:F2},{map.RefId:F2}");

                    /* Torque greater than 0 */
                    double t = Tolerance;
                    do
                    {
                        temp = 9999999.0;
                        is_find = false;

                        for (int i = 0; i < TorqueMaps.Length; i++)
                        {
                            if (TorqueMaps[i].Torque > 0.0
                                && TorqueMaps[i].Torque >= t - Tolerance
                                && TorqueMaps[i].Torque < t + Tolerance)
                            {
                                if (TorqueMaps[i].Iq == 0.0 && TorqueMaps[i].Id == 0.0)
                                {
                                    continue;
                                }

                                //double current = Math.Sqrt(TorqueMaps[i].Iq * TorqueMaps[i].Iq + TorqueMaps[i].Id * TorqueMaps[i].Id);
                                double current = TorqueMaps[i].Iq * TorqueMaps[i].Iq + TorqueMaps[i].Id * TorqueMaps[i].Id;

                                double value = current / TorqueMaps[i].Torque;

                                if (temp > value)
                                {
                                    temp = value;
                                    map.Iq = TorqueMaps[i].Iq;
                                    map.Id = TorqueMaps[i].Id;
                                    map.Torque = TorqueMaps[i].Torque;
                                    map.RefIq = TorqueMaps[i].RefIq;
                                    map.RefId = TorqueMaps[i].RefId;
                                    is_find = true;
                                }
                            }
                        }
                        if (is_find)
                            writer.WriteLine($"{map.Iq:F2},{map.Id:F2},{map.Torque:F2},{map.RefIq:F2},{map.RefId:F2}");

                        t += Tolerance * 2;
                    } while (t <= torqueMax + Tolerance * 2);

                    return true;
                }
            }
            catch { }

            return false;
        }

        /// <summary>
        /// 
        /// </summary>
        /// <param name="filePath"></param>
        /// <returns></returns>
        public List<MTPA> GetMTPA()
        {
            //List<MTPA> result = new List<MTPA>();
            //double torqueMax = 0.0;
            //TorqueMap map = new TorqueMap();
            //double temp;
            //bool is_find;

            //try
            //{
            //    if (TorqueMaps == null)
            //        return result;

            //    for (int i = 0; i < TorqueMaps.Length; i++)
            //    {
            //        /* Find the maximum torque */
            //        if (TorqueMaps[i].Torque > torqueMax)
            //        {
            //            torqueMax = TorqueMaps[i].Torque;
            //        }
            //    }

            //    /* Torque greater than 0 */
            //    double t = Tolerance;
            //    do
            //    {
            //        temp = 9999999.0;
            //        is_find = false;

            //        for (int i = 0; i < TorqueMaps.Length; i++)
            //        {
            //            if (TorqueMaps[i].Torque > 0.0
            //                && TorqueMaps[i].Torque >= t - Tolerance
            //                && TorqueMaps[i].Torque < t + Tolerance)
            //            {
            //                if (TorqueMaps[i].Iq == 0.0 && TorqueMaps[i].Id == 0.0)
            //                {
            //                    continue;
            //                }

            //                //double current = Math.Sqrt(TorqueMaps[i].Iq * TorqueMaps[i].Iq + TorqueMaps[i].Id * TorqueMaps[i].Id);
            //                double current = TorqueMaps[i].Iq * TorqueMaps[i].Iq + TorqueMaps[i].Id * TorqueMaps[i].Id;

            //                double value = current / TorqueMaps[i].Torque;

            //                if (temp > value)
            //                {
            //                    temp = value;
            //                    map.Iq = TorqueMaps[i].Iq;
            //                    map.Id = TorqueMaps[i].Id;
            //                    map.Torque = TorqueMaps[i].Torque;
            //                    map.RefIq = TorqueMaps[i].RefIq;
            //                    map.RefId = TorqueMaps[i].RefId;
            //                    is_find = true;
            //                }
            //            }
            //        }
            //        if (is_find)
            //            result.Add(new MTPA { iq = map.Iq, id = map.Id, torgue = map.Torque, radius = (Math.Truncate(Math.Sqrt(map.Iq * map.Iq + map.Id * map.Id) * 100) / 100.0) });

            //        t += Tolerance * 2;
            //    } while (t <= torqueMax + Tolerance * 2);

            //    /* The last two repetitions */
            //    if (result.Count >= 2
            //        && result[result.Count - 1].torgue == result[result.Count - 2].torgue
            //        && result[result.Count - 1].iq == result[result.Count - 2].iq
            //        && result[result.Count - 1].id == result[result.Count - 2].id)
            //    {
            //        result.RemoveAt(result.Count - 1);
            //    }

            //    return result.OrderBy(it => it.radius).ToList();
            //}
            //catch { }

            List<MTPA> result = new List<MTPA>();
            double currentMax = 0.0;
            TorqueMap map = new TorqueMap();
            double temp;
            bool is_find;

            try
            {
                if (TorqueMaps == null)
                    return result;

                for (int i = 0; i < TorqueMaps.Length; i++)
                {
                    /* Find the maximum current */
                    double current = Math.Truncate(Math.Sqrt(TorqueMaps[i].Iq * TorqueMaps[i].Iq + TorqueMaps[i].Id * TorqueMaps[i].Id) * 1000) / 1000.0;
                    if (current > currentMax)
                    {
                        currentMax = current;
                    }
                }

                double t = Tolerance;
                do
                {
                    temp = 9999999.0;
                    is_find = false;

                    for (int i = 0; i < TorqueMaps.Length; i++)
                    {
                        if (TorqueMaps[i].Iq == 0.0 && TorqueMaps[i].Id == 0.0)
                        {
                            continue;
                        }

                        double current = Math.Truncate(Math.Sqrt(TorqueMaps[i].Iq * TorqueMaps[i].Iq + TorqueMaps[i].Id * TorqueMaps[i].Id) * 1000) / 1000.0;

                        if (current > 0.0
                            && current >= t - Tolerance
                            && current < t + Tolerance)
                        {
                            double value = current / TorqueMaps[i].Torque;

                            if (temp > value)
                            {
                                temp = value;
                                map.Iq = TorqueMaps[i].Iq;
                                map.Id = TorqueMaps[i].Id;
                                map.Torque = TorqueMaps[i].Torque;
                                map.RefIq = TorqueMaps[i].RefIq;
                                map.RefId = TorqueMaps[i].RefId;
                                is_find = true;
                            }
                        }
                    }
                    if (is_find)
                        result.Add(new MTPA { iq = map.Iq, id = map.Id, torgue = map.Torque, radius = (Math.Truncate(Math.Sqrt(map.Iq * map.Iq + map.Id * map.Id) * 100) / 100.0) });

                    t += Tolerance * 2.0;
                } while (t <= currentMax + Tolerance * 2.0);

                /* The last two repetitions */
                if (result.Count >= 2
                    && result[result.Count - 1].torgue == result[result.Count - 2].torgue
                    && result[result.Count - 1].iq == result[result.Count - 2].iq
                    && result[result.Count - 1].id == result[result.Count - 2].id)
                {
                    result.RemoveAt(result.Count - 1);
                }

                result = result.OrderBy(it => it.radius).ToList();

                // Interpolation
                while (result[result.Count - 1].id >= -128)
                {
                    int index = result.Count - 1;
                    result.Add(new MTPA { iq = result[index].iq + 0.4, id = result[index].id - 1.0, torgue = result[index].torgue, radius = result[index].radius });
                }
            }
            catch { }

            //int Pn = 0;
            //try
            //{
            //    Pn = 4;
            //}
            //catch
            //{
            //    return result;
            //}

            //double Ke = 0;
            //try
            //{
            //    Ke = 13.2;
            //    Ke /= 1000;
            //}
            //catch
            //{
            //    return result;
            //}

            //double Ld = 0.000115;
            //try
            //{
            //    Ld = 115;
            //    Ld /= 1000000;
            //}
            //catch
            //{
            //    return result;
            //}

            //double Lq = 0.000290;
            //try
            //{
            //    Lq = 290;
            //    Lq /= 1000000;
            //}
            //catch
            //{
            //    return result;
            //}

            //double psi = 10 * Math.Sqrt(6) * Ke / Pn / Math.PI;

            //double Id = 0;
            //double Iq = 0;
            //double Id_max = 153;
            //double Iq_max = 128.6;
            //double torgue = 0;
            //double theta = Math.PI;
            //double radius = 0.2;

            //for (radius = 0.2; radius <= Math.Min(Id_max, Iq_max); radius += 0.2)
            //{
            //    MTPA mtpa = new MTPA();
            //    mtpa.torgue = 0;
            //    mtpa.radius = radius;
            //    for (theta = Math.PI; theta >= 0.5 * Math.PI; theta -= 0.01 * Math.PI)
            //    {
            //        Id = radius * (Math.Cos(theta));
            //        Iq = radius * (Math.Sin(theta));
            //        torgue = 1.5 * Pn * (psi * Iq + (Ld - Lq) * Id * Iq);
            //        if (torgue >= mtpa.torgue)
            //        {
            //            mtpa.torgue = torgue;
            //            mtpa.id = Id;
            //            mtpa.iq = Iq;
            //        }
            //    }
            //    result.Add(mtpa);
            //}

            return result;
        }

        /// <summary>
        /// 
        /// </summary>
        /// <param name="filePath"></param>
        /// <returns></returns>
        public List<MTPA> GetMTPA1()
        {
            List<MTPA> result = new List<MTPA>();
            int Pn = 0;
            try
            {
                Pn = 4;
            }
            catch
            {
                return result;
            }


            var ke = Ke;
            ke /= 1000;



            var ld = Ld;

            ld /= 1000000;


            var lq = Lq;

            lq /= 1000000;


            double psi = 10 * Math.Sqrt(6) * ke / Pn / Math.PI;

            double Id = 0;
            double Iq = 0;
            double Id_max = 153;
            double Iq_max = 128.6;
            double torgue = 0;
            double theta = Math.PI;
            double radius = 0.2;

            for (; ; radius += 0.2)
            {
                MTPA mtpa = new MTPA();
                mtpa.torgue = 0;
                mtpa.radius = radius;
                for (theta = Math.PI; theta >= 0.5 * Math.PI; theta -= 0.01 * Math.PI)
                {
                    Id = radius * (Math.Cos(theta));
                    Iq = radius * (Math.Sin(theta));
                    torgue = 1.5 * Pn * (psi * Iq + (ld - lq) * Id * Iq);
                    if (torgue >= mtpa.torgue)
                    {
                        mtpa.torgue = torgue;
                        mtpa.id = Id;
                        mtpa.iq = Iq;
                    }
                }
                if (Math.Abs(mtpa.id) > Math.Abs(Id_max)) break;
                result.Add(mtpa);
            }

            return result;
        }
    }
}
