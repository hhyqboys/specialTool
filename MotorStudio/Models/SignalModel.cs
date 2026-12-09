using Sumarte.Mvvm.Models;
using Sumarte.Protocols.Transforms;
using System.IO;
using System.Xml.Serialization;

namespace Sumarte.MotorStudio.Models
{
    /// <summary>
    /// The class is used to define a motor control related signals detail information.
    /// </summary>
    public class SignalModel : FileModel
    {
        /// <summary>
        /// The string type signal
        /// </summary>
        public const int STR = 0;

        /// <summary>
        /// The unsigned byte type signal
        /// </summary>
        public const int U8 = 2;

        /// <summary>
        /// The unsigned short type signal
        /// </summary>
        public const int U16 = 3;

        /// <summary>
        /// The signed short type signal
        /// </summary>
        public const int S16 = 4;

        /// <summary>
        /// The unsigned integer type signal
        /// </summary>
        public const int U32 = 5;

        /// <summary>
        /// The signed type signal.
        /// </summary>
        public const int S32 = 6;

        /// <summary>
        /// The float type signal, which need to transform
        /// </summary>
        public const int FLOAT = 7;
        

        /// <summary>
        /// The float type signal, which need to transform
        /// </summary>
        public const int BCD = 8;

        /// <summary>
        /// The length of the signals
        /// </summary>
        private byte _length = 0;

        /// <summary>
        /// The signal need to be monitored or not.
        /// </summary>
        public bool Poll { get; set; } = false;

        /// <summary>
        /// Plot the data.
        /// </summary>
        public bool Plot { get; set; } = false;
        public bool IsRead { get; set; } = true;
        public bool IsWrite { get; set; } = true;

        public bool IsEnabled { get; set; } = true;
        /// <summary>
        /// The index of the signal in the signal list.
        /// </summary>
        public uint ShowIndex { get; set; } = 0;
        /// <summary>
        /// Serialize the request identifier to hex format.
        /// </summary>
        [XmlElement(ElementName ="Id")]
        public string IdHex
        {
            get => Id.ToString("x");
            set => Id = Convert.ToUInt16(value, 16);
        }

        /// <summary>
        /// The identifier of the data
        /// </summary>
        [XmlIgnore]
        public UInt16 Id { get; set; }

        /// <summary>
        /// The human readable name of the data
        /// </summary>
        public string? Name { get; set; }

        /// <summary>
        /// The accessing property of the data. The data always have reading property.
        /// </summary>
        public bool Writable { get; set; } = false;

        /// <summary>
        /// The humam readable text for which the data expressing.
        /// </summary>
        public string? Unit { get; set; } = "N/A";

        /// <summary>
        /// The data type of the data
        /// </summary>
        public int Type { get; set; }

        /// <summary>
        /// The human readable description of the data.
        /// </summary>
        public string? Description { get; set; }

        /// <summary>
        /// The length of the data
        /// </summary>
        public byte Length 
        { 
            get
            {
                byte retval = _length;

                switch (Type)
                {
                    case U8:
                        retval = 1;
                        break;

                    case U16:
                    case S16:
                        retval = 2;
                        break;

                    case U32:
                    case S32:
                    case FLOAT:
                        retval = 4;
                        break;

                    default:
                        break;
                }

                return retval;
            }
            set => _length = value;
        }

        public byte Offset { get; set; } = 1;

        /// <summary>
        /// The transform which used to transform between the physical data and raw data.
        /// </summary>
        public ValueTable? Table { get; set; }

        /// <summary>
        /// The value of the data
        /// </summary>
        public string? Value { get; set; }

        /// <summary>
        /// The default value of the data
        /// </summary>
        public string? DefaultValue { get; set; }

        /// <summary>
        /// The transform which used to transform between the physical data and raw data.
        /// </summary>
        [XmlIgnore]
        public Affine? Affine { get; set; }
       




        /// <summary>
        /// 
        /// </summary>
        /// <returns></returns>
        public override bool BuildReferences()
        {
            if (Table != null)
            {
                Table.Update();
            }

            return true;
        }
    }
}
