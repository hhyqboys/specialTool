// <copyright file=CanfdDatalinkPdu company="Sumarte Technology">
// Copyright (c) 2025 All Rights Reserved
// </copyright>
// <author>zhangjianhang@sumarte.com</author>
// <date>2025/7/15</date>
// <summary></summary>
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Sumarte.Protocols
{
    /// <summary>
    /// The class define the CAN FD datalink layer.
    /// </summary>
    public class CanfdDatalinkPdu : CanDatalinkPdu
    {
        /// <summary>
        /// speed up
        /// </summary>
        public byte canfdExp { get; set; }

        /// <summary>
        /// Call the method to create a new CANFD datalink pdu.
        /// </summary>
        public CanfdDatalinkPdu() => Data = new byte[64];

    }
}
