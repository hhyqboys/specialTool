using MotorStudio.Services;
using Sumarte.MotorStudio.Models;
using Sumarte.MotorStudio.Mvvm;
using Sumarte.Mvvm.Commands;
using Sumarte.Protocols;
using Sumarte.Protocols.Diag;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Input;

namespace Sumarte.MotorStudio.ViewModels
{
    public class ReadSnapshotViewModel : ViewModel<ReadSnapshotModel>
    {
        private string _context = string.Empty;
        private UdsService _uds;
        private List<SignalModel>? _signalModels;
        public float RShunt { get; set; } = 0.0084f;
        public float Aop { get; set; } = 0.662f;

        public float VbusAop { get; set; } = 41.5f;

        public float NominalBusVoltage { get; set; } = 72.0f;

        public float AdcRefVolt { get; set; } = 3.3f;


        public  string Context
        {
            get=> _context;
            set
            {
                _context = value;
                OnPropertyChanged(nameof(Context));
            }
        }
        public ICommand Read_Snapshot => new AsyncCommand(async sender =>
        {
            Context = string.Empty;
            if (_uds.Running && _signalModels !=null)
            {
                Context += "state\tflag\trefiq\trefid\tiq\tid\tvq\tvd\ttheta\tspeed\n";
                foreach (var sig in _signalModels)
                {
                    var readservice = new Service22();
                    readservice.Id = sig.Id;
                    readservice.ParsePayload = w =>
                    {
                        for(var i = 0; i < 10; i++)
                        {
                            try
                            {

                                Context += w.ReadByte().ToString("X2") + "\t";
                                Context += w.ReadByte().ToString("X2") + "\t";
                                //w.ReadUInt16();//read 2 bytes 
                                Context += $"{Math.Round(w.ReadInt16() * AdcRefVolt / (65536 * RShunt * Aop),1)}\t";
                                Context += $"{Math.Round(w.ReadInt16() * AdcRefVolt / (65536 * RShunt * Aop),1)}\t";
                                Context += $"{Math.Round(w.ReadInt16() * AdcRefVolt / (65536 * RShunt * Aop),1)}\t";
                                Context += $"{Math.Round(w.ReadInt16() * AdcRefVolt / (65536 * RShunt * Aop),1)}\t";

                                Context += $"{Math.Round(w.ReadInt16() * NominalBusVoltage / (1.73205 * 32768),1)}\t";
                                Context += $"{Math.Round(w.ReadInt16() * NominalBusVoltage / (1.73205 * 32768),1)}\t";
                                Context += $"{Math.Round((double)(w.ReadInt16() * 180 / 32768), 1)}\t";
                                Context += Math.Round((w.ReadInt16() * 0.6),1).ToString();
                                Context += "\n";
                            }
                            catch
                            {

                            }
                        }

                        return 0;
                    };
                    Pdu? pdu = await _uds.Request(readservice.BuildRequest());
                    if( pdu != null)readservice.ParseResponse(pdu);
                    await Task.Delay(50);
                }
                
            }
        });
        public ReadSnapshotViewModel(UdsService uds,List<SignalModel>? signalModels) 
        {
            _uds = uds;
            _signalModels = signalModels;
        }
    }
}
