using Sumarte.Mvvm.Models;
using Sumarte.Protocols;
using Sumarte.Protocols.Diag;
using Sumarte.Protocols.Transforms;
using Sumarte.Protocols.Uart;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Documents;
using System.Xml.Linq;
using System.Xml.Serialization;

namespace Sumarte.MotorStudio.Models
{
    /// <summary>
    /// The model for sumarte motor control ultility.
    /// </summary>
    public class MonitorModel : FileModel
    {
        /// <summary>
        /// RSHUNT (R value of shunt)
        /// </summary>
        //[XmlIgnore]
        public float RShunt { get; set; } = 0.0084f;

        /// <summary>
        /// AMPLIFICATION_GAIN (Amplification gain of sampling circuit)
        /// </summary>
       // [XmlIgnore]
        public float Aop { get; set; } = 0.662f;

        /// <summary>
        /// 
        /// </summary>
       // [XmlIgnore]
        public float VbusAop { get; set; } = 41.0f;

        /// <summary>
        /// ADC_REFERENCE_VOLTAGE (ADC ref voltage value)
        /// </summary>
       // [XmlIgnore]
        public float AdcRefVolt { get; set; } = 3.3f;

        /// <summary>
        /// The nominal bus voltage.
        /// </summary>
        //[XmlIgnore]
        public float NominalBusVoltage { get; set; } = 72.0f;

        /// <summary>
        /// The all available affines transform.
        /// </summary>
        [XmlIgnore]
        public List<Affine> Affines => BuildAffines();

        /// <summary>
        /// Build the affine transforms from the current sampling parameters.
        /// Call this after changing <see cref="RShunt"/>, <see cref="Aop"/>,
        /// <see cref="VbusAop"/> or <see cref="AdcRefVolt"/> so existing signal
        /// bindings pick up the updated coefficients.
        /// </summary>
        private List<Affine> BuildAffines()
        {
            return new List<Affine>
            {
                new Affine
                {
                    Unit = "KW",
                    K = 1
                },
                new Affine
                {
                    Unit = "A",
                    K = AdcRefVolt / (65536 * RShunt * Aop)
                },
                new Affine
                {
                    Unit = "V[Bus]",
                    K = AdcRefVolt * VbusAop / 65535
                },
                new Affine
                {
                    Unit = "V",
                     K = AdcRefVolt * VbusAop / 65535
                },
                new Affine
                {
                    Unit = "RPM",
                    K = 0.6
                },
                new Affine
                {
                    Unit = "rad",
                    K = 1
                },
                new Affine
                {
                    Unit = "Degree",
                    K = 180.0 / 32768,
                },
                new Affine
                {
                    Unit = "Celsius",
                    K = 1,
                },
                new Affine
                {
                    Unit = "%",
                    K = 1,
                }
            };
        }

        /// <summary>
        /// The all available signals
        /// </summary>
        public List<SignalModel> Signals { get; set; } = new List<SignalModel>();

        /// <summary>
        /// The all available signals
        /// </summary>
        public List<SignalModel> CustomSignals { get; set; } = new List<SignalModel>();
        /// <summary>
        /// The method is class factory for protocol stack. The UART protocol stack will be creted
        /// as default.
        /// </summary>
        /// <param name="datalink">The lowest protocol layer</param>
        /// <returns>The application layer.</returns>
        public Protocol? BuildProtocolStack(Datalink datalink)
        {
            // Create the default protocol stack for the UART datalink.
            if (datalink is UartDataLink)
            {
                // The application is UDS protocol.
                Uds uds = new Uds();

                // Register the UDS as the high level protocol of the UART datalink.
                datalink.AddHighLevelProtocol(uds);

                return uds;
            }

            return null;
        }

        /// <summary>
        /// The default contructor for the motor control ultility model.
        /// </summary>
        public MonitorModel() { }

        /// <summary>
        /// The method is used to find a affine which unit is the same as the given parameter.
        /// </summary>
        /// <param name="unit"></param>
        /// <returns></returns>
        public Affine? FindAffineByUnit(string? unit)
        {
            Affine? result = null;

            // Check the unit.
            if (unit != null)
            {
                foreach (var affine in Affines)
                {
                    if (unit.Equals(affine.Unit))
                    {
                        result = affine;
                        break;
                    }
                }
            }

            return result;
        }

        /// <summary>
        /// Rebuild the affine coefficients and rebind them to every signal.
        /// </summary>
        public void RefreshAffines()
        {
            foreach (var signal in Signals)
            {
                signal.Affine = FindAffineByUnit(signal.Unit);
            }
        }

        /// <summary>
        /// The method is used to build the internal references
        /// </summary>
        /// <returns></returns>
        public override bool BuildReferences()
        {
            RefreshAffines();

            foreach (var signal in Signals)
            {
                signal.BuildReferences();
            }

            return base.BuildReferences();
        }
    }
}
