// Shared families (beta): many brands build their wireless mice on the same few chips, so one short protocol reads dozens
// of models. Protocol facts (USB IDs, frames, offsets) as documented by the open-source project BatteryHub
// (github.com/krisgfx9/Wireless-Device-Battery-Monitor); this is our own code, not theirs.
// - Only exact USB IDs are asked, never a whole vendor: a wrong question can hang some receivers.
// - Every request only ASKS for battery, charging or link state. Protocols with one fixed question send just that;
//   the ones that hold a conversation (Talk) have each request checked against Allowed right before it is written.
// - Most models were never tested by us, so a device is taken over from the generic reader only once it has answered.
using System;
using System.Collections.Generic;
using System.Globalization;

namespace GearBattery
{
    static partial class Families
    {
        // protocol ; brand ; model (empty: "<brand> mouse") ; USB IDs. c = the device's own cable, * = tested on hardware by BatteryHub
        static readonly string[] Table =
        {
            "compx;Pulsar;;3710:5406* 5407 5501 3510c*",
            "compx;VXE;VXE R1;3554:F58A F58Cc F58E 373B:1272c",
            "compx;VXE;VXE R1 SE+;373B:1085 3554:F58Fc",
            "compx;VXE;VXE Mad R;373B:104D* 103Fc*",
            "compx;VXE;;3554:F505 F506c",
            "compx;Redragon;Redragon M916 Pro;3554:F55D* F55Ec",
            "compx;Redragon;Redragon M913;3554:F5D5*",
            "compx;Attack Shark;Attack Shark R11 Ultra;3554:FB44 FB43c",
            "compx;Compx;Wireless mouse;3554:F527*",
            "compx;Hitscan;Hitscan Hyperlight;3770:0200*",
            "compx;HECATE;HECATE G5M PRO;35BB:D3FB* D3FAc D3FCc D3FDc D013",
            "compx;HECATE;HECATE G2M PRO;35BB:D011",
            "compx;HECATE;HECATE G5M Ultra;35BB:D017",
            "compx;HATOR;HATOR Quasar 3;379A:3328 0CEC 3319 0CF0 0CEF 3308 3331",
            "compx;HATOR;HATOR Pulsar;379A:3904* 3907 3906 3901 3930",
            "compx;HATOR;HATOR Stellar;379A:3608",
            "compx;HELLYBERRY;HELLYBERRY HM47;379A:A202",
            "compx;CHERRY XTRFY;;046A:0330*",
            "compx;Corsair;Sabre V2 Pro Wireless;1B1C:2B2A* 2B34 2B35 2B28",
            "compx;ENDORFY;ENDORFY LIV Wireless;3299:00A7 00A6 3738:00AE* 00B0 00B1 00B2",
            "compx;DAREU;;260D:1175 1261 1257 1118 1112 1334 1227 1156 1115 1219 1288 1108",
            "compx;Philips;Philips Evnia mouse;25AA:400F",
            "compx;Pwnage;Pwnage Symm 3;3662:2012*",
            "compx;G-Wolves;;33E4:1619c 2119c 2619c 2719c 3519c 3619c 4219c 4718c 4719c 5219c 5418c 5419c 5618c 5619c",

            "compx4;DAREU;DAREU A950 Wing;260D:1154* 1196c*",
            "compx4;Zenith;Zenith Pro;260D:1114* 1143c",
            "compx4;Chimera;Chimera V2;3554:F512*",
            "compx4;VGN;;3554:F502c F503 F50Ac F50B FB49 FB58 391D:1A05",
            "compx4;VGN;VGN F1 SE;3554:F511c FB50 FB51c",
            "compx4;VGN;VGN Y2 Ultra;3554:FB3Dc FB3E",
            "compx4;VGN;VGN UFO Pro;3554:FB4A",
            "compx4;VGN;VGN UFO Ultra;3554:FB4B",
            "compx4;VGN;VGN Y2 Master;3554:FB52 FB53c",
            "compx4;VGN;VGN Y2 Pro Max;3554:FB54 FB55c",
            "compx4;VGN;VGN F2 Master;3554:FB56 FB57c",
            "compx4;VGN;VGN Dragonfly 3 Master;3554:FB59c 391D:1005c",
            "compx4;VGN;VGN Dragonfly 3 MasterGT;391D:101Dc 1A1A",
            "compx4;VGN;VGN F2 MasterGT;391D:102D 1032c",
            "compx4;VGN;VGN Y2 V2 MasterGT;391D:1034c 1A2F",
            "compx4;VGN;VGN F2 Turbo;391D:1035c 1A30",
            "compx4;VGN;VGN F2 Turbo+;391D:1036c 1A31",
            "compx4;VGN;VGN F1 V2 SE+;391D:1038c 1A32",

            "compxsplit;DAREU;DAREU EM901X;260D:1074* 1090c*",
            "compxsplit;DAREU;;260D:1062 1079 2017 1026 2013",
            "compxsplit;Sharkoon;Sharkoon SGM50W;260D:1125",
            "compxsplit;iRocks;iRocks M31R;14A5:C009",
            "compxsplit;Kensington;Kensington SlimBlade Pro;047D:80D6",
            "compxsplit;G-Wolves;G-Wolves Hati S;33E4:00AA",
            "compxsplit;G-Wolves;G-Wolves HSK Plus ACE;33E4:001A",
            "compxsplit;Lenovo;Legion R360;3554:FD01",

            "driver;LAMZU;LAMZU Maya X;373E:001Cc 001D 001E 0016 37B0:003Ac 003B 0044c 001Fc",
            "driver;LAMZU;LAMZU Tachi;37B0:0005c 000B 000C",
            "driver;LAMZU;LAMZU Tachi Lite;37B0:001Cc 001E",
            "driver;LAMZU;LAMZU Inca;37B0:0009c 000F 0010",
            "driver;LAMZU;LAMZU Maya;37B0:0011c 0013 0015 003Cc 0050c",
            "driver;LAMZU;LAMZU Paro;37B0:0007c 000D 000E",
            "driver;LAMZU;LAMZU Thorn;37B0:0017c 0019 001B",
            "driver;LAMZU;LAMZU Thorn V2;37B0:0021c 0003 0023 0030c 0032 0040c",
            "driver;LAMZU;LAMZU Atlantis OG Champion;37B0:0025c 0027",
            "driver;LAMZU;LAMZU Atlantis Mini;37B0:0028c 002B 002A 003Ec 003F",
            "driver;LAMZU;LAMZU Maya M;37B0:002Cc 0052c",
            "driver;LAMZU;LAMZU Orcus;37B0:0042c 0056c",
            "driver;LAMZU;LAMZU Mini;37B0:0046c 0054",
            "driver;Arbiter;Arbiter Studio Akitsu;373E:000A 0009c 0039 0038c",
            "driver;Arbiter;Arbiter Studio Akitsu Medium;373E:0067* 0066c*",
            "driver;WLMouse;WLMouse Beast X 8K;36A7:A883* A884c",
            "driver;WLMouse;WLMouse Beast X Mini Pro;36A7:A868* A869c*",
            "driver;WLMouse;WLMouse Beast X Pro;36A7:A870 A871c*",
            "driver;WLMouse;WLMouse Beast X Mini;36A7:A885 A886c",
            "driver;WLMouse;WLMouse Beast MAX;36A7:A880* A881c",
            "driver;WLMouse;;36A7:A882* A866c A867c",
            "driver;WLMouse;WLMouse Sword X 8K;36A7:A878 A879c",
            "driver;WLMouse;WLMouse Beast X V2 8K;36A7:A856",
            "driver;WLMouse;WLMouse Beast G;36A7:A860 A861c",
            "driver;WLMouse;WLMouse HUAN;36A7:A863 A864c A859c",
            "driver;WLMouse;WLMouse STRIDER;36A7:A872 A873c",
            "driver;WLMouse;WLMouse YING;36A7:A874* A875c",
            "driver;Glorious;Glorious Model O Wireless;258A:2022* 2011c",
            "driver;Glorious;Glorious Model D Wireless;258A:2023 2012c",
            "driver;Glorious;Glorious Model O- Wireless;258A:2024 2013c",
            "driver;Glorious;Glorious Model D- Wireless;258A:2025 2014c",
            "driver;Glorious;Glorious Model O 2 Wireless;258A:2033",
            "driver;Glorious;Glorious Model D 2 PRO;258A:2036 201Ac",
            "driver;Glorious;;258A:2034",
            "driver;Hitscan;Hitscan Hyperlight X;3770:0136c",
            "driver;Hitscan;Hitscan Hyperlight N;3770:0194c",
            "driver;G-Wolves;G-Wolves HTM Plus;33E4:3817 3808c",
            "driver;G-Wolves;G-Wolves HSK Pro 2.0;33E4:6817 6808c",
            "driver;G-Wolves;G-Wolves HTXU;33E4:5617 5608c",
            "driver;G-Wolves;G-Wolves Fenrir Pro;33E4:3617 3608c",
            "driver;G-Wolves;G-Wolves VUK;33E4:3917 3908c",
            "driver;G-Wolves;G-Wolves HT-S2;33E4:7913 7904c",
            "driver;G-Wolves;G-Wolves Fenrir Max;33E4:3717 3708c",
            "driver;G-Wolves;G-Wolves HTS Ultra;33E4:5317 5308c",
            "driver;G-Wolves;G-Wolves HTR;33E4:7713 7704c",
            "driver;G-Wolves;G-Wolves Fenrir;33E4:3517 3508c",
            "driver;G-Wolves;G-Wolves HT-S2 Pro;33E4:7917 7908c",
            "driver;G-Wolves;G-Wolves HSK Pro;33E4:5817 5808c",
            "driver;G-Wolves;G-Wolves HTX Mini;33E4:2717 2708c",
            "driver;G-Wolves;G-Wolves HTS Plus;33E4:5417 5408c",
            "driver;G-Wolves;G-Wolves HTX;33E4:5717 5708c",
            "driver;G-Wolves;G-Wolves HSK Plus;33E4:5917 5908c",
            "driver;G-Wolves;G-Wolves HSK Lite;33E4:7203 7204c",
            "driver;G-Wolves;G-Wolves HTR Pro;33E4:7717 7708c",
            "driver;G-Wolves;G-Wolves HSK Pro ACE;33E4:5803 5804c",
            "driver;G-Wolves;G-Wolves HTS Plus ACE;33E4:5403 5404c",
            "driver;G-Wolves;G-Wolves HTX ACE;33E4:5703 5704c",
            "driver;G-Wolves;G-Wolves HSK Plus ACE;33E4:5903 5904c",
            "driver;Pwnage;Pwnage StormBreaker;3662:2004",
            "driver;Pwnage;Pwnage Trinity CF;3662:2006",
            "driver;ThundeRobot;ThundeRobot ML903;2022:2865 2869 2867c",
            "driver;MCHOSE;MCHOSE AX5;2023:F024",
            "driver;Darmoshark;Darmoshark 4K dock mouse;2023:F006",
            "driver;Noir;Noir M2 Pro;2023:F038",
            "driver;Higround;;35AB:0004 0005",
            "driver;EVGA;EVGA X20;3842:2402",

            "bitmouse;ATK;ATK / VXE mouse;373B:1216* 133F 11DC 12F5 12CD 129E",
            "bitmouse;VXE;VXE R1 NK;373B:124Cc",
            "bitmouse;VXE;VXE R1 SE+;373B:12DCc",
            "bitmouse;ATK;ATK A9 PRO MAX 2.0;373B:11DBc 1264c",
            "bitmouse;ATK;ATK A9 PLUS 2.0;373B:1224c 1263c",
            "bitmouse;ATK;ATK A9 2.0;373B:1223c",
            "bitmouse;ATK;ATK A9 3.0;373B:1305c",
            "bitmouse;ATK;ATK PHANTOM ULTIMATE;373B:1312c",
            "atkzero;ATK;ATK ZERO;373B:1154c 124F 1155",
            "holtek;ATK;ATK mouse;373B:1178 10F0 112Dc",
            "holtek;CHERRY;CHERRY MW 5500;046A:0133",

            "vaxee;VAXEE;;3057:1002* 2002* 2001 1011c* 1013c 1014c 1015c",
            "sonix;Pulsar;Pulsar X2 V3;3710:3402c 3406c 5403",
            "sonix;Pulsar;Pulsar Feinmann F01;3710:5404",
            "sonix;Pulsar;;484D:1002",
            "b4;Pulsar;Pulsar PRO / ZywOo The Chosen X;3710:5405 7401c",

            "launcher;WAIZOWL;WAIZOWL OGM;1915:0728 07A0 07A3",
            "launcher;Darmoshark;Darmoshark M3;1915:0805 0801 073A 073E 0809",
            "launcher;Orbital;Orbital Pathfinder;1915:0746 080C",
            "launcher;Beast;Beast One Pro;1915:0810",
            "launcher;HM420;HM420 mouse;1915:074E",
            "launcher;Lethal Gaming Gear;Lethal Gaming Gear LA-1;1915:0724",
            "launcher;TRIAINA;TRIAINA 8K;1915:3301",
            "launcher;MSI;MSI Versa Wireless MLG;0DB0:E52E",
            "msi;MSI;MSI Versa 300 Elite;0DB0:9E22*",
            "msi;MSI;MSI Clutch GM31;0DB0:0D3C* 0D3Bc",

            "nordic;Sprime;Sprime PM1;1915:AC1C* AD8C AC11c AC12c AC13c",
            "ninjutso;Ninjutso;Ninjutso Sora V2;1915:AE1C* AE11c*",

            "rongyuan;MonsGeek;MonsGeek / Akko keyboard;3151:4011* 5038*",
            "rongyuan;Akko;Akko Air 01;3151:5006*",
            "rongyuan;AJAZZ;AJAZZ AJ159 APEX;3151:5007",
            "rongyuan;Attack Shark;Attack Shark / AJAZZ mouse;3151:402D*",
            "rongyuan;Rongyuan;Wireless device;3151:4014 4017 4021 4027 4038 5008 5020 5026 502B 5031 5037 503D 503F 5040 5042 5045 504B 504E 5050 5052 5055 505A " +
                "046A:012F 0DB0:197E 8E9A 145F:0376 038D 14A5:C045 25AA:2008 4008 4018 342D:E3E0 E3E1 E3E2 E3E6 E3E7 E3E8 E3F5 E3F6 E3F7 E3FB E3FC E3FD 347A:A302 A305 " +
                "374A:A205 A217 A220 A223 A226 A229 A234 A237 A251 A263 A268 A272 A281 A311 A314 A319 A322 A329 A334 A340 A355 379A:1804 1806 1807 38A9:0002 " +
                "38EE:0000 0002 0004 0039 391D:1A04 1A08 1A0E 1A13 1A25 1A2B 1A34 2017 2A05",

            "avnera;Razer;BlackShark V2 Pro (2020);1532:0528",
            "avnera;Razer;Barracuda X (2021);1532:0536*",
            "nari;Razer;Nari;1532:051C",
            "nari;Razer;Nari Ultimate;1532:051A",
            "nari;Razer;Nari Essential;1532:051E",
            "v3x;Razer;BlackShark V3 X HyperSpeed;1532:057D* 057Cc 0A5B 1021",
            "v3;Razer;BlackShark V3;1532:057A 0A58 101E",
            "v3;Razer;BlackShark V3 Pro;1532:0A55 101B",
            "v2hs;Razer;BlackShark V2 HyperSpeed;1532:0565",
            "v2hs;Razer;Barracuda X Chroma;1532:0574",
            "v2hs;Razer;Kraken V4;1532:056C",
            "v2hs;Razer;Kraken Kitty V3 Pro;1532:0588",
            "v4pro;Razer;Kraken V4 Pro;1532:0568",

            "gen2;SteelSeries;Aerox 3 Wireless Gen 2;1038:1890 1892c",
            "gamebuds;SteelSeries;Arctis GameBuds;1038:230A 2317",
            "elite;SteelSeries;Arctis Nova Elite;1038:2244",
            "omni;SteelSeries;Arctis Nova Pro Omni;1038:2270 2290",
            "arctispro;SteelSeries;Arctis Pro Wireless;1038:1290",

            "hx66;HyperX;Cloud III Wireless;03F0:0FCC 05B7 0C9D*",
            "hx66;HyperX;Cloud Flight 2;03F0:0AC1",
            "hx66core;HyperX;Cloud II Core Wireless;03F0:069F 0995 0795",
            "hx06;HyperX;Cloud Flight for PlayStation;03F0:0C8C",
            "hx0c;HyperX;Cloud III S Wireless;03F0:06BE",
            "hx0c;HyperX;Cloud Stinger 3;03F0:03C6",
            "hx21;HyperX;Cloud Flight;03F0:0E90",
            "hx50;HyperX;Pulsefire Haste 2 Core Wireless;03F0:0AB5*",
            "hx50;HyperX;Pulsefire Haste 2 Wireless;03F0:0F98* 0D97c*",
            "hx50;HyperX;Pulsefire Haste 2 Mini Wireless;03F0:0DA0*",
            "hx50;HyperX;Pulsefire Saga Pro;03F0:06BF",
            "hx50;HyperX;Pulsefire Haste 2 Pro;03F0:0CBD",
            "hx51;HyperX;Pulsefire Haste Wireless;03F0:028E* 048Ec*",
            "hxdart;HyperX;Pulsefire Dart;0951:16E1*",

            "bragi;Corsair;Corsair wireless mouse;1B1C:2B00* 1BDC* 1BA6",
            "bragi;Corsair;Scimitar Elite Wireless SE;1B1C:2B22c",
            "bragihs;Corsair;HS80 MAX Wireless;1B1C:0A97",
            "bragihs;Corsair;HS80 RGB Wireless;1B1C:0A6B",
            "bragihs;Corsair;Virtuoso MAX Wireless;1B1C:2A03",
            "bragihs;Corsair;Corsair wireless headset;1B1C:2A08 2A02",

            "asusk;ASUS;ROG Azoth;0B05:1A85 1A83",
            "asusk;ASUS;ROG Azoth 96 HE;0B05:1C10",
            "asusk;ASUS;ROG Azoth Extreme;0B05:1B3F",
            "asusk;ASUS;ROG Azoth Extreme SE;0B05:1CEF",
            "asusk;ASUS;ROG Azoth X;0B05:1C25 1C24",
            "asusk;ASUS;ROG Strix Scope II 96;0B05:1AAE",
            "asusk;ASUS;ROG Strix Scope II 96 RX;0B05:1B78",
            "asuskany;ASUS;ROG Strix Scope RX TKL;0B05:1A07",
            "asuskf;ASUS;ROG Falchion;0B05:193E 193C",
            "asuskfany;ASUS;ROG Falchion RX;0B05:1B04",
            "asuskr;ASUS;ROG keyboard;0B05:1B42 1CF1 1AB0 1B7A",
            "asuskrf;ASUS;ROG Falchion RX Low Profile;0B05:1B06",
            "asusm;ASUS;ROG Chakram X;0B05:1A1A 1A18",
            "asusm;ASUS;ROG Gladius III;0B05:197F 197D",
            "asusm;ASUS;ROG Gladius III Aimpoint;0B05:1A72 1A70",
            "asusm;ASUS;ROG Gladius III EVA-02;0B05:1B0C 1B0A",
            "asusm;ASUS;ROG Harpe Ace;0B05:1A94 1A92",
            "asusm;ASUS;ROG Harpe Ace Extreme;0B05:1B67",
            "asusm;ASUS;ROG Harpe Ace Mini;0B05:1B63",
            "asusm;ASUS;ROG Harpe II Ace;0B05:1C69",
            "asusm;ASUS;ROG Keris Aimpoint;0B05:1A68 1A66",
            "asusm;ASUS;ROG Keris II Ace;0B05:1B16",
            "asusm;ASUS;ROG Keris II Origin;0B05:1C0C",
            "asusm;ASUS;ROG Keris II KJP;0B05:1D4C",
            "asusm;ASUS;ROG Spatha X;0B05:1979 1977",
            "asusm;ASUS;TUF Gaming M4 Wireless;0B05:19F4",
            "asusm;ASUS;TX Gaming Mouse;0B05:1A8D",
            "asusm;ASUS;TX Gaming Mouse Mini;0B05:1AF5 1AF3",
            "asusm;ASUS;TUF Gaming Mini Miku;0B05:1C57 1C56",
            "asusm25;ASUS;ROG Chakram;0B05:18E5 18E3",
            "asusm25;ASUS;ROG Keris Wireless;0B05:1960 195E",
            "asusm25;ASUS;ROG Keris EVA;0B05:1A59 1A57",
            "asusm25;ASUS;ROG Pugio II;0B05:1908 1906",
            "asusm25;ASUS;ROG Strix Impact II Wireless;0B05:1949 1947",
            "asusgladius2;ASUS;ROG Gladius II Wireless;0B05:18A0",
            "asuscarry;ASUS;ROG Strix Carry;0B05:18B4",
            "asusmr;ASUS;ROG mouse;0B05:1B68 1B69 1B65 1AD0 1A6A 1B1A 1B18 1C0E 1D4E",
            "asusmr;ASUS;ROG Strix Impact III Wireless;0B05:1AD7",
            "asushs;ASUS;ROG Pelta;0B05:1B84 1B82c",
            "asushs;ASUS;ROG Delta II;0B05:1AFA 1E6B",
            "asusbuds;ASUS;ROG Cetra Open;0B05:1CAC*",

            "kc4k;Keychron;Keychron 4K mouse;3434:D038",
            "kcffc1;Keychron;Keychron mouse;3434:D028 D029* D05A D026*",
            "kcffc1;Keychron;Keychron M5;3434:D048c",
            "kcffc1;Keychron;Keychron G6 HE;3434:D09Dc",
            "kcffc1;Keychron;Keychron BM25;3434:D062c*",
            "kctelink;Keychron;Keychron M mouse;3434:D030* D031 D032c D033c D035c D036c D03Ec D03Bc D03Dc D03Fc D044c",
            "telink;Machenike;Machenike L7;248A:FF4C* FF4Ec*",
            "telink;Acer;Acer OMR404;248A:FF41",
            "telink;ARDOR;ARDOR GAMING Fury Plus;248A:FF43",
            "telink;RAKK;RAKK Kaptan;248A:FF4B",

            "jabra;Jabra;Jabra headset;0B0E:2E51* 2548c*",
            "jblread;JBL;JBL Quantum 350;0ECB:206B*",
            "jblread;JBL;JBL Quantum 610;0ECB:205C",
            "jblread;JBL;JBL Quantum 360;0ECB:2115",
            "jblread;JBL;JBL Quantum 810;0ECB:2069*",
            "jblread;JBL;JBL Quantum 800;0ECB:203E*",
            "jblread;JBL;JBL Quantum 600;0ECB:203C",
            "jblv3;JBL;JBL Quantum 650;0ECB:2125* 2126c*",
            "jblv3;JBL;JBL Quantum 650X;0ECB:213B 213Dc",
            "jblv3;JBL;JBL Quantum 950;0ECB:2127 2128c",
            "jblv3;JBL;JBL Quantum 950X;0ECB:213E 2140c",
            "jblv3;JBL;JBL Quantum 520;0ECB:218D 218Ec",
            "jblv3;JBL;JBL Quantum 520X;0ECB:21A7 21A9c",
            "jblv3;JBL;JBL Quantum 850;0ECB:219A 219Bc",
            "blk;MCHOSE;MCHOSE X9;3837:6045*",
            "blk;MCHOSE;MCHOSE V9 Turbo;3837:600A* 6009 600D",
            "blk;ATK;ATK N9 V2;373B:1262 12D4 12D6",
            "blk;Lomz;Lomz Clear W;2B0D:0168",
            "blk;SPC Gear;Crave Pro Wireless;3299:2725",
            "blk;Corsair;HS35 v3 Wireless;1B1C:2A13",
            "blk;VXE;VXE V1;10D6:0019",
            "hecate;HECATE;HECATE G5 Max;35BB:A00B* A211c*",
            "fractal;Fractal Design;Fractal Scape;36BC:0001* 2001c*",

            "bitdo;8BitDo;8BitDo Ultimate 2 Wireless;2DC8:310B* 6012* 6013",
            "bitdo;8BitDo;8BitDo Ultimate 3-mode;2DC8:202F",
            "bitdo;8BitDo;8BitDo Ultimate 2C Wireless;2DC8:301B 301A 310A",
            "bitdo;8BitDo;8BitDo Ultimate 2.4G;2DC8:3012 3013 3109",
            "bitdo;8BitDo;8BitDo Ultimate Bluetooth;2DC8:6007",
            "bitdo;8BitDo;8BitDo Pro 3;2DC8:6009",
            "bitdo;8BitDo;8BitDo Pro 2;2DC8:6003 6006",
            "bitdo;8BitDo;8BitDo SN30 Pro;2DC8:6001 6101",
            "bitdo;8BitDo;8BitDo SF30 Pro;2DC8:6000 6100",
            "bitdo;8BitDo;8BitDo Ultimate Wireless;2DC8:3106",
            "gsinfo;GameSir;GameSir Nova Lite;3537:1098 100Fc 1040",
            "gsinfo7;GameSir;GameSir Nova Vision;3537:10BD 1141c",
            "gsinfo7;GameSir;GameSir T3XS;3537:10BE 105Ac",
            "gsbase;GameSir;GameSir Cyclone 3;3537:10ED 10EF",
            "gsbase;GameSir;GameSir N3S;3537:10E8 10E9",
            "gssap;GameSir;GameSir Super Nova;3537:103E* 100Ec",
            "gssap;GameSir;GameSir Tarantula Pro;3537:1050",
            "flydigi;Flydigi;Flydigi Vader 5 Pro;37D7:2401",
            "flydigi;Flydigi;Flydigi Apex 5;37D7:2501*",
            "flydigi;Flydigi;Flydigi Apex 6;37D7:2502",
            "mojhon;MOJHON;MOJHON gamepad;E2B7:122C 413D:2104 2204 2106 3537:2106",

            "evmouse;Redragon;Redragon K1NG M999;320F:226F*",
            "evmouse;HECATE;HECATE G3M PRO;320F:706E 706B 7065",
            "evmouse;HECATE;HECATE G4M PRO;320F:7063",
            "evmouse;HECATE;HECATE G4K;320F:7067",
            "evmouse;HECATE;HECATE G5M Pro;35BB:D00B",
            "evmouse;HECATE;HECATE RX01;35BB:D00F",
            "evmouse;Delux;;320F:225B 228A 2260",
            "evmouse;L8;L8 Max;320F:2284 225F",
            "evmouse;Wireless;Wireless mouse;320F:2261 227C 222F 3662:0002",
            "evmouse;Kondor;Kondor SG7;320F:2298",
            "evmouse;CB;CB Umbra;320F:22B5",
            "evmouse;F18;F18 wireless mouse;320F:22AF",
            "evmouse;AJAZZ;AJAZZ AJ199 PRO;320F:2275",
            "evmouse;AULA;AULA X9 Ultra;320F:22B6",
            "evmouse;Lenovo;Legion M410;17EF:6197 6198",
            "evmouse;Lenovo;Legion M220;17EF:627F",
            "evmouse;WALLHACK;WALLHACK M-001;3879:1110",
            "evmouse;Akko;;38EE:0024 000D 0028",
            "evmouse;WLMouse;WLMouse mouse;36A7:A887",
            "evmouse;HUAWEI;HUAWEI Mouse CD26 SE;12D1:10D1",
            "sum1a;Akko;Akko Dash V9;38EE:000C* 000F*",
            "nearlink;ThundeRobot;ThundeRobot ML903 NearLink;369B:0024* 0114 0134 0023",
            "nearlink;L8;L8 Max NearLink;369B:0014 0044 0144",
            "nearlink;Metapanda;Metapanda P1;369B:00B3",
            "nearlink;IQUNIX;IQUNIX Q101 MS;369B:0184",
            "nearlink;AJAZZ;AJAZZ NearLink mouse;363C:FF93 FF99 FF9B FF9D FF9F A8A9:2222",
            "nearlink;Rapoo;Rapoo NearLink mouse;24AE:186A",
            "nearlink;HUAWEI;HUAWEI Mouse CD26-R;12D1:10D8",
            "nearlink;X7s;X7s Pro Max;3973:0213",
            "nearlink;CHERRY;CHERRY M50 Wireless;046A:01D3",
            "yjx;MCHOSE;MCHOSE G3 V2;3837:4245* 418Cc*",
            "yjx;Philips;Philips Evnia mouse;25AA:2012 2010",
            "yjx;Armaggeddon;Armaggeddon GMK-100;04E8:7021",
            "yjx;Firewing;Firewing K81;A8A6:3353",
            "yjx;AJAZZ;;A8A4:2266",
            "yjx;EXX;EXX 8K mouse;1209:3A88",
            "yjx;EWEADN;EWEADN 8K mouse;1209:5A87",
            "sino;Redragon;Redragon M602-KS;258A:002F*",
            "sino;HATOR;HATOR Pulsar;258A:002E",
            "sino;Lenovo;Legion M500;258A:009A",
            "sino;Lenovo;Legion M5;17EF:617E",
            "sino;Lenovo;Legion M5 Pro;17EF:618B",
            "sino;Lenovo;Legion M7;17EF:6166",
            "sino;Trust;Trust REDEX V2;145F:0320",
            "bei0;EWEADN;EWEADN S9;372E:1026* 1033 103D 1055 1027c 1029c 105Ec 108Dc",
            "bei2;Royal Kludge;RK M3;372E:1019* 102Ac",
            "bei2;MACHENIKE;MACHENIKE L9 X1;372E:101F 1020c 104Fc",
            "booster;GAMEBOOSTER;GAMEBOOSTER GB-WM18W;36A4:4001* 4000c B6A4:4000c* 4001",
            "booster;AULA;AULA SC580 EVO;B6A4:40C1",
            "booster;Fantech;Fantech KANATA Wireless;B6A4:40A1",
            "booster;EWEADN;EWEADN G2 SE;B6A4:4091",
            "mcinv;MCHOSE;MCHOSE L7 / A7 / M7;5253:1020*",
            "mcinv;MCHOSE;MCHOSE A5 V2 Ultra;3837:100C*",
            "mcinv;MCHOSE;MCHOSE A7 V2 Ultra+;3837:100B 4021c",
            "mcinv;MCHOSE;MCHOSE A7X Ultra;3837:1009 4011c",
            "mcinv;MCHOSE;MCHOSE K7 Ultra;3837:1001*",
            "xm2we;Endgame Gear;Endgame Gear XM2we;3367:1961* 1960",
            "nin06;Ninjutso;Ninjutso Ten;093A:EB01* E020c*",
            "nin06;Ninjutso;Ninjutso Sora V3;093A:EB02 E010c",
            "cooler;Cooler Master;Cooler Master MM712 / MM731;2516:01B7* 0169c 0167c",
            "crociris;CROCIRIS;CROCIRIS X7;36F9:AA20*",
            "semicom;MSI;MSI VERSA 300 WIRELESS;0DB0:CBE2",

            "evkey;ENDORFY;ENDORFY Celeris 1800;3738:00BB 00BD",
            "evkey;ENDORFY;ENDORFY Thock V2;3738:00C1 00C3 00C5 00C7",
            "evkey;Redragon;Redragon K719 PRO;320F:511C",
            "evkey;Redragon;Redragon K552 Wireless;320F:22AA",
            "evkey;Akko;;320F:5152",
            "evkey;FL ESPORTS;FL ESPORTS CMK NX108;320F:50BD",
            "evkey;Wireless;Wireless keyboard;320F:50C1 50A0 50E5 5125",
            "evkey;AJAZZ;AJAZZ AK992;320F:50C3*",
            "evkey;ATK;ATK Z87;373B:1012*",
            "evkey;ATK;ATK V100;373B:305F*",
            "evkey;Lofree;Lofree Hyzen 67;388D:0025",
            "evkey;Varmilo;;3783:9001",
            "evkey;Ducky;Ducky One X;3233:0018 001A 001C",
            "evkey;HATOR;HATOR Icefall Mecha TKL;379A:0903",
            "evkey;Lenovo;Legion K7;17EF:614B",
            "evkey;Lenovo;XiaoXin K5 Pro;17EF:61A2",
            "evkey;Xiaomi;Xiaomi MK71 Pro;2717:50A9",
            "evkey;Rapoo;Rapoo V500PRO;24AE:407B",
            "iqunix;IQUNIX;;320F:5048*",
            "sum1ak;CHERRY;CHERRY MX 3.0S Wireless;046A:00EA* 00E3c* 01CF 01CEc 0305",
            "sum1ak;CHERRY;CHERRY MX-LP 2.1;046A:01B7* 01B2c*",
            "sum1ak;CHERRY;CHERRY PIXIU;046A:01E4* 01F9 01E8",
            "sum1ak;CHERRY;CHERRY MX 8.3;046A:01DB 01DAc",
            "sum1ak;CHERRY;CHERRY MX 8.2;046A:00EC 00E5c 01C3 01C2c",
            "sum1ak;CHERRY;CHERRY MX 2.0S;046A:01AC 01E0",
            "sum1ak;CHERRY;CHERRY MX 10.1;046A:01F1",
            "semico;Attack Shark;Attack Shark X98;1A2C:8FFF* A034c",
            "semico;AJAZZ;AJAZZ AK820 Max Plus;1A2C:A036c",
            "semico;Wireless;Wireless keyboard;1A2C:A047 8FF0",
            "semicom;Lenovo;Lenovo MK9 Pro;17EF:61E7",
            "ff60;AJAZZ;AJAZZ / AULA / EPOMAKER keyboard;05AC:024F*",
            "ff60;AJAZZ;AJAZZ keyboard;0C45:FDFD FEFD",
            "ff60;WEIKAV;WEIKAV / AULA keyboard;0C45:FEF9* FEFA",
            "ff60;EPOMAKER;EPOMAKER P75;342D:E479",
            "ff60;EPOMAKER;EPOMAKER TIDE 75;342D:E471",
            "ff60;EPOMAKER;EPOMAKER Galaxy100;342D:E489",
            "ff60;RSQ;RSQ keyboard;342D:E411",
            "ff60;Royal Kludge;RK keyboard;342D:E485 E487 E453",
            "ff60;Redragon;Redragon K742B;342D:E4BC",
            "ff60;MonsGeek;MonsGeek M1 V5;342D:E4C2 E4C5 E4D2",
            "ff60;MonsGeek;MonsGeek M2 V5;342D:E4D3",
            "ff60;Akko;Akko Gem 01;342D:E4E3",
            "ff60;WEIKAV;;342D:E51A E537 E554",
            "ff60;Weikav;Lucky65;342D:E407 E538",
            "ff60;Wireless;Wireless keyboard;342D:E49F EA80 E40B E406 E421 E494 E50A E543 36B0:30BD 2003 3005 30DB 28E9:3199 CB0C CB66 A1C3:B0BB 55D4:0664 FFFE:003D 222C:111C",
            "ff60;Lofree;Lofree Flow2;388D:0003",
            "ff60;MSI;MSI FORGE keyboard;0DB0:0CA0 8A8F",
            "ff60;NuPhy;NuPhy Air75 V2;19F5:3245",
            "ff60;NuPhy;NuPhy Halo75 V2;19F5:32F5",
            "ff60;NuPhy;NuPhy Air96 V2;19F5:3265",
            "ff60;Lemokey;Lemokey keyboard;362D:D030",
            "ff60;QwertyKeys;;362D:D028 D101 D107 1310 1313 1316 1329 132B 514B:4D02",
            "ff60;JamesDonkey;JamesDonkey A3 HE;362D:150C",
            "ff60;ATK;ATK A87 Pro;373B:111F",
            "ff60;ATK;ATK A98 Pro;373B:1151",
            "ff60;ATK;ATK YOGO 75 PRO;373B:11FF",
            "ff60;MADLIONS;MAD60;373B:1053",
            "ff60;REKT;REKT Hiro 60;373B:1193",
            "ff60;Vortex;Vortex NS75;FFFE:0047",
            "ff60;Meletrix;Meletrix Zoom75;6D66:8888 1EA7:CED3",
            "ff60;Meletrix;Meletrix Zoom64;6D66:8572",
            "ff60;CIDOO;;36B0:3122 3035 30CC",
            "ff60;EVO;EVO keyboard;36B0:300E 30A9 30C3",
            "ff60;IQUNIX;IQUNIX EV63;3869:63E1 7C18",
            "ff60;HATOR;HATOR Rockfall 3 Wireless;379A:0303",
        };

        // ---------------------------------------------------------------- lookup
        internal struct Entry { public ushort Line; public bool Cable, Tested; }
        static readonly Dictionary<uint, Entry> index = new Dictionary<uint, Entry>();
        internal static readonly List<uint> Twice = new List<uint>();   // listed more than once (a test keeps it empty)
        static readonly Dictionary<uint, Proto> made = new Dictionary<uint, Proto>();
        static readonly HashSet<uint> proven = new HashSet<uint>();

        static Families()
        {
            for (int i = 0; i < Table.Length; i++)
            {
                uint vid = 0;
                foreach (var word in Table[i].Split(';')[3].Split(' '))
                {
                    string t = word;
                    int colon = t.IndexOf(':');
                    if (colon > 0) { vid = uint.Parse(t.Substring(0, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture); t = t.Substring(5); }
                    uint id = (vid << 16) | uint.Parse(t.Substring(0, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                    if (index.ContainsKey(id)) Twice.Add(id);
                    index[id] = new Entry { Line = (ushort)i, Cable = t.IndexOf('c', 4) > 0, Tested = t.EndsWith("*", StringComparison.Ordinal) };
                }
            }
        }

        internal static Dictionary<uint, Entry> Index { get { return index; } }
        internal static string ProtocolOf(uint id) { return Table[index[id].Line].Split(';')[0]; }

        public static uint Id(ushort vid, ushort pid) { return ((uint)vid << 16) | pid; }
        public static bool IsProven(uint id) { lock (proven) return proven.Contains(id); }
        public static void Prove(uint id) { lock (proven) proven.Add(id); }
        internal static void Forget() { lock (proven) proven.Clear(); }

        public static Proto For(ushort vid, ushort pid)
        {
            uint id = Id(vid, pid);
            Entry e;
            if (!index.TryGetValue(id, out e)) return null;
            lock (made)
            {
                Proto p;
                if (made.TryGetValue(id, out p)) return p;
                var f = Table[e.Line].Split(';');
                p = Make(f[0], pid, e.Cable);
                p.Brand = f[1]; p.Name = f[2].Length > 0 ? f[2] : f[1] + " " + p.Kind.ToString().ToLowerInvariant();
                p.Vid = vid; p.Pids = new[] { pid };
                p.Cable = e.Cable; p.FixedName = true; p.Unproven = true;
                made[id] = p;
                return p;
            }
        }

        // ---------------------------------------------------------------- the protocols
        static Proto Make(string protocol, ushort pid, bool cable)
        {
            const DeviceKind mouse = DeviceKind.Mouse, headset = DeviceKind.Headset;
            switch (protocol)
            {
                case "compx": return new Proto { Kind = mouse, Page = 0xFF02, Usage = 2, InLen = 17, OutLen = 17, Allowed = CompxAllowed, Talk = a => Compx(a, true, 500) };
                case "compx4": return new Proto { Kind = mouse, Page = 0xFF02, Usage = 2, InLen = 17, OutLen = 17, Allowed = CompxAllowed, Talk = a => Compx(a, false, 1000) };
                case "compxsplit": return new Proto { Kind = mouse, Page = 0xFF02, Usage = 2, FeatLen = 17, SetFeature = true, ReplyPage = 0xFF01, Allowed = CompxAllowed, Talk = CompxSplit };
                case "driver": return new Proto { Kind = mouse, Exact = true, Page = 0xFFFF, Usage = 0, FeatLen = 65, SetFeature = true, GetFeature = true, Allowed = q => Same(q, DriverAsk), Talk = a => Driver(a, cable) };
                case "bitmouse": return new Proto { Kind = mouse, Page = 0xFF05, Usage = 1, InLen = 64, OutLen = 64, Allowed = BitAllowed, Talk = a => Bit(a, cable) };
                case "atkzero": return new Proto { Kind = mouse, Page = 0xFF05, Usage = 1, InLen = 64, OutLen = 64, Allowed = BitAllowed, Talk = a => AtkZero(a, cable) };
                case "holtek": return new Proto { Kind = mouse, Page = 0xFF10, Usage = 1, InLen = 65, FeatLen = 9, SetFeature = true, Allowed = q => Same(q, HoltekAsk), Talk = Holtek };
                case "vaxee": return new Proto { Kind = mouse, Page = 0xFF05, Usage = 1, FeatLen = 64, SetFeature = true, GetFeature = true, Allowed = VaxeeAllowed, Talk = Vaxee };
                case "sonix": return new Proto { Kind = mouse, Page = 0xFFFF, Usage = 1, FeatLen = 65, SetFeature = true, GetFeature = true, HighestMi = true, GetAfter = 50, Allowed = SonixAllowed, Talk = a => Sonix(a, cable) };
                case "b4": return new Proto { Kind = mouse, Exact = true, Page = 1, Usage = 0, InLen = 65, OutLen = 65, Queries = B4 };
                case "launcher": return new Proto { Kind = mouse, Page = 0xFF0A, Usage = 1, InLen = 65, OutLen = 65, Queries = Launcher };
                case "msi": return new Proto { Kind = mouse, Mi = 1, InLen = 65, OutLen = 65, Queries = Msi };
                case "nordic":
                case "ninjutso": return new Proto { Kind = mouse, Page = 0xFFA0, Usage = 1, FeatLen = 32, SetFeature = true, GetFeature = true, GetAfter = 20, Allowed = q => Same(q, NordicAsk), Talk = a => Nordic(a, cable, protocol == "ninjutso") };
                case "rongyuan": return new Proto { Kind = mouse, Page = 0xFFFF, Usage = 2, FeatLen = 7, SetFeature = true, GetFeature = true, GetAfter = 20, Allowed = q => Same(q, RongAsk), Talk = a => Rong(a, pid == 0x4011) };
                case "avnera":
                case "nari": return new Proto { Kind = headset, Mi = protocol == "nari" ? 5 : 3, Page = 0xFF00, Usage = 1, FeatLen = 64, SetFeature = true, GetFeature = true, SettleSeconds = 10, Allowed = q => Same(q, AvneraAsk), Talk = a => Avnera(a, protocol == "nari") };
                case "v3x": return new Proto { Kind = headset, Mi = 0, FeatLen = 64, SetFeature = true, GetFeature = true, GetAfter = 60, SettleSeconds = 10, MinSeconds = 300, Allowed = V3XAllowed, Talk = V3X };
                case "v3": return new Proto { Kind = headset, Mi = 5, Page = 0xFF14, Usage = 1, SettleSeconds = 10, MinSeconds = 300, Queries = V3 };
                case "v2hs": return new Proto { Kind = headset, Page = 0xFF14, Usage = 1, SettleSeconds = 10, MinSeconds = 300, Queries = V3 };
                case "v4pro": return new Proto { Kind = headset, Page = 0xFF00, Usage = 1, OutLen = 64, SettleSeconds = 10, MinSeconds = 300, Queries = V3 };
            }
            var more = MakeMore(protocol, pid, cable);   // Protocols.cs
            if (more == null) throw new ArgumentException(protocol);
            return more;
        }

        static bool Len(byte[] r, int n) { return r != null && r.Length >= n; }

        // the request is exactly this one, zeros after it
        static bool Same(byte[] q, byte[] ask)
        {
            if (q == null) return false;
            for (int i = 0; i < Math.Max(q.Length, ask.Length); i++)
                if ((i < q.Length ? q[i] : 0) != (i < ask.Length ? ask[i] : 0)) return false;
            return true;
        }

        // ---- Compx: 08 <command> … <checksum>, all 17 bytes add up to 55. 03 asks if the mouse is linked, 04 for the battery
        static byte[] CompxAsk(byte cmd) { var q = new byte[17]; q[0] = 8; q[1] = cmd; q[16] = (byte)(0x55 - 8 - cmd); return q; }
        static bool CompxAllowed(byte[] q) { return Same(q, CompxAsk(3)) || Same(q, CompxAsk(4)); }
        static bool CompxReply(byte[] r, byte cmd)
        {
            if (!Len(r, 17) || r[0] != 8 || r[1] != cmd) return false;
            int sum = 0;
            for (int i = 0; i < 17; i++) sum += r[i];
            return (sum & 0xFF) == 0x55;
        }

        static Reading Compx(Ask ask, bool link, int ms)
        {
            byte[] l = link ? ask(CompxAsk(3), r => CompxReply(r, 3), ms) : null;
            if (l != null && l[6] == 0) return new Reading { Off = true };
            var b = ask(CompxAsk(4), r => CompxReply(r, 4) && r[6] <= 100, ms);
            if (b == null) return l != null ? new Reading() : null;   // linked but silent: asleep
            return new Reading { Level = b[6], Charging = b[7] != 0 };
        }

        // the same question as a feature report, answered on the next collection as input report 09
        static Reading CompxSplit(Ask ask)
        {
            var b = ask(CompxAsk(4), r => Len(r, 8) && r[0] == 9 && r[1] == 4 && r[2] == 0 && r[6] <= 100, 1000);
            return b == null ? null : new Reading { Level = b[6], Charging = b[7] != 0 };
        }

        // ---- "DriverCore" (LAMZU, WLMouse, Glorious, G-Wolves…): status A1/A2 = answered, any other Ax = mouse asleep
        static readonly byte[] DriverAsk = { 0, 0, 0, 2, 2, 0, 0x83 };
        static Reading Driver(Ask ask, bool cable)
        {
            bool asleep = false;
            Func<byte[], bool> match = delegate (byte[] r)
            {
                int o = DriverAt(r);
                if (o < 0) return false;
                if (r[o] == 0xA1 || r[o] == 0xA2) return r[o + 7] <= 100;
                asleep = true;
                return false;
            };
            var b = ask(DriverAsk, match, 400) ?? ask(DriverAsk, match, 500);
            if (b == null) return asleep ? new Reading() : null;
            int at = DriverAt(b);
            if (b[at + 7] == 0 && !cable) return new Reading { Off = true };   // a receiver without its mouse
            return new Reading { Level = b[at + 7], Charging = b[at + 6] == 1 };
        }
        // where the status is: byte 1, or 0 on units that leave the report ID out; -1: not a reply (or our own request)
        static int DriverAt(byte[] r)
        {
            if (Len(r, 9) && (r[1] & 0xF0) == 0xA0 && r[4] == 2 && r[6] == 0x83) return 1;
            if (Len(r, 9) && (r[0] & 0xF0) == 0xA0 && r[3] == 2 && r[5] == 0x83) return 0;
            return -1;
        }

        // ---- ATK / VXE "NK" mice: 08 <sum> 72 02 00 <target> <command> 01
        static byte[] BitAsk(byte target, byte cmd, bool summed)
        {
            var q = new byte[64];
            q[0] = 8; q[2] = 0x72; q[3] = 2; q[5] = target; q[6] = cmd; q[7] = 1;
            q[1] = (byte)(summed ? 0x72 + 2 + target + cmd + 1 : 0x7D);
            return q;
        }
        static bool BitAllowed(byte[] q)
        {
            return Same(q, BitAsk(1, 7, true)) || Same(q, BitAsk(1, 0x0F, true)) || Same(q, BitAsk(0, 7, false)) || Same(q, BitAsk(0, 8, false));
        }
        static bool BitReply(byte[] r, byte cmd) { return Len(r, 8) && r[0] == 8 && r[1] == 0x72 && r[2] != 0xFF && r[5] == cmd && r[6] == 1; }

        static Reading Bit(Ask ask, bool cable)
        {
            var b = ask(BitAsk(1, 7, true), r => BitReply(r, 7) && r[7] >= 1 && r[7] <= 100, 700);
            if (b == null) return null;
            var c = cable ? null : ask(BitAsk(1, 0x0F, true), r => BitReply(r, 0x0F), 700);
            return new Reading { Level = b[7], Charging = cable || (c != null && c[7] == 1) };
        }

        static Reading AtkZero(Ask ask, bool cable)
        {
            var b = ask(BitAsk((byte)(cable ? 0 : 1), 7, false), r => BitReply(r, 7) && r[2] == 0 && r[7] <= 100, 500);
            return b == null ? null : new Reading { Level = b[7], Charging = cable };
        }

        // ---- Holtek (ATK 8K Nano dongle): asked by feature report, answered by an input report
        static readonly byte[] HoltekAsk = { 0, 0x82 };
        static Reading Holtek(Ask ask)
        {
            var b = ask(HoltekAsk, r => Len(r, 10) && r[0] == 0x82, 700);
            if (b == null) return null;
            int level = b[8] & 0x7F;
            if (b[9] == 0) return new Reading { Off = true };
            return level < 1 || level > 100 ? new Reading() : new Reading { Level = level, Charging = (b[8] & 0x80) != 0 };
        }

        // ---- VAXEE: 0E A5 <question> 01 01; byte 3 is the direction, and 02 there would WRITE: refused by VaxeeAllowed
        static byte[] VaxeeAsk(byte what) { return new byte[] { 0x0E, 0xA5, what, 1, 1 }; }
        static bool VaxeeAllowed(byte[] q) { return Same(q, VaxeeAsk(0x0B)) || Same(q, VaxeeAsk(0x10)); }
        static Reading Vaxee(Ask ask)
        {
            // level 0 looks exactly like our own request read back, so it is not taken for an answer
            Func<byte[], bool> level = r => Len(r, 6) && r[0] == 0x0E && r[1] == 0xA5 && r[2] == 0x0B && r[4] == 1 && r[5] >= 1 && r[5] <= 20;
            var b = ask(VaxeeAsk(0x0B), level, 250) ?? ask(VaxeeAsk(0x0B), level, 250);
            if (b == null) return null;
            var c = ask(VaxeeAsk(0x10), r => Len(r, 6) && r[0] == 0x0E && r[1] == 0xA5 && r[2] == 0x10 && r[4] == 1, 250);
            return new Reading { Level = b[5] * 5, Charging = c != null && c[5] != 0 };
        }

        // ---- Pulsar X2 V3 and others: 00 00 08 <81 level, 83 charging> 01 … 16-bit sum. Status 01 answered, 05 mouse away
        // The 1K dongle 3710:5402 is left out on purpose: overlapping requests can hang it until it is replugged.
        static byte[] SonixAsk(byte what)
        {
            var q = new byte[65];
            q[2] = 8; q[3] = what; q[4] = 1; q[63] = (byte)(8 + what + 1);
            return q;
        }
        static bool SonixAllowed(byte[] q) { return Same(q, SonixAsk(0x81)) || Same(q, SonixAsk(0x83)); }
        static Reading Sonix(Ask ask, bool cable)
        {
            bool away = false;
            Func<byte, Func<byte[], bool>> match = what => delegate (byte[] r)
            {
                if (!Len(r, 8) || r[2] != 8 || r[3] != what || r[4] != 1) return false;
                away = r[1] == 5;
                return r[1] == 1;
            };
            var b = ask(SonixAsk(0x81), match(0x81), 400) ?? ask(SonixAsk(0x81), match(0x81), 400);
            if (b == null) return away ? new Reading { Off = true } : null;
            if (b[7] > 100) return new Reading();   // FF: no reading yet
            if (b[7] == 0 && !cable) return new Reading { Off = true };
            var c = cable ? null : ask(SonixAsk(0x83), match(0x83), 400);
            return new Reading { Level = b[7], Charging = cable || (c != null && c[7] == 1) };
        }

        // ---- single questions; offsets without the report ID 0
        static Query[] B4(ushort pid)
        {
            return new[] { new Query { Req = new byte[] { 0, 0xB4 }, Match = r => Len(r, 7) && r[0] == 0xB4 && r[1] <= 100 && r[5] == 0x40 && r[6] <= 1,
                Apply = (r, x) => { x.Level = r[1]; x.Charging = r[6] == 1; } } };
        }

        static byte LauncherSum(byte[] r, int from)
        {
            int sum = 0;
            for (int i = 0; i < 63; i++) sum += r[from + i];
            return (byte)(0xA1 - sum);
        }
        static Query[] Launcher(ushort pid)
        {
            var q = new byte[65];
            q[1] = 0x41; q[3] = 0x81; q[4] = 1; q[64] = LauncherSum(q, 1);
            return new[] { new Query { Req = q, Match = r => Len(r, 64) && r[0] == 0x41 && (r[2] == 0x8C || r[2] == 0x8E) && r[3] == 1 && r[6] <= 100 && r[63] == LauncherSum(r, 0),
                Apply = (r, x) => { if (r[6] == 0) x.Off = true; x.Level = r[6]; x.Charging = r[5] != 0; } } };
        }

        static Query[] Msi(ushort pid)
        {
            return new[] { new Query { Req = new byte[] { 0, 0x0F, 0x20 }, Match = r => Len(r, 15) && r[0] == 0x0F && r[1] == 0x20 && (r[14] & 0x7F) <= 100,
                Apply = (r, x) => { x.Level = r[14] & 0x7F; x.Charging = (r[14] & 0x80) != 0; x.Off = r[14] == 0; } } };
        }

        // same frame as the BlackShark V3 Pro
        static Query[] V3(ushort pid)
        {
            return new[] { Brands.V3Query(0x21, (v, x) => { if (v <= 100) x.Level = v; }), Brands.V3Query(0x2A, (v, x) => { x.Charging = v == 1; }) };
        }

        // ---- Sprime PM1 and Ninjutso Sora V2 (1915 is a chip maker's ID: exact IDs only, AC0B is a bootloader)
        static readonly byte[] NordicAsk = { 5, 0x15, 0, 0, 1 };
        static Reading Nordic(Ask ask, bool cable, bool ninjutso)
        {
            bool empty = false;
            Func<byte[], bool> match = delegate (byte[] r)
            {
                if (!Len(r, 13) || r[0] != 5 || r[1] != 0x15 || r[9] > 100) return false;
                if (r[9] == 0 && r[10] == 0 && r[11] == 0 && r[12] == 0) { empty = true; return false; }   // not ready, or no mouse
                return true;
            };
            var b = ask(NordicAsk, match, 150) ?? ask(NordicAsk, match, 200);
            if (b == null) return empty ? new Reading { Off = true } : null;
            if (b[12] == 0 && !cable) return new Reading { Off = true };
            bool full = b[11] != 0 || (ninjutso && b[9] == 0);
            return new Reading { Level = full ? 100 : b[9], Charging = b[10] != 0 };
        }

        // ---- Rongyuan receivers (Attack Shark, AJAZZ, Akko, MonsGeek…): one byte for the keyboard, one for the mouse
        static readonly byte[] RongAsk = { 0, 0xF7 };
        static Reading Rong(Ask ask, bool noOfflineFlag)
        {
            var b = ask(RongAsk, r => Len(r, 7) && r[2] <= 100 && r[3] <= 100 && (r[2] | r[3] | r[4] | r[5] | r[6]) != 0, 300);
            if (b == null) return null;
            if (b[3] > 0 && b[5] == 0 && !noOfflineFlag) return new Reading { Level = b[3], Kind = DeviceKind.Mouse };
            if (b[2] > 0 && (b[4] == 0 || noOfflineFlag)) return new Reading { Level = b[2], Kind = DeviceKind.Keyboard };
            return new Reading { Off = true };
        }

        // ---- Razer headsets of 2020-21 on an Avnera chip. The level jumps while charging, so none is given then
        static readonly byte[] AvneraAsk = { 0xFF, 0x0A, 0, 0xFD, 4, 0x12, 0xF1, 2, 5 };
        static Reading Avnera(Ask ask, bool nari)
        {
            bool stale = false;
            var b = ask(AvneraAsk, delegate (byte[] r)
            {
                if (!Len(r, 15) || r[0] != 0xFF || r[3] != 0xFE || r[4] != 0x12 || r[5] != 4 || r[6] != 0x1F || r[7] != 8 || r[8] != 5) return false;
                if (r[1] == 1) stale = true;
                return r[1] == 0x0F && r[2] == 5 && r[14] <= 100;
            }, 600);
            if (b == null) return stale ? new Reading { Off = true } : null;   // the receiver has nothing new: headset off
            if (b[12] == 0 && b[13] == 0) return new Reading { Off = true };
            byte st = nari ? b[9] : b[11];
            if (st == 6) return new Reading { Level = 100, Charging = true };
            return st == (nari ? 5 : 9) ? new Reading { Charging = true } : new Reading { Level = b[14] };
        }

        // ---- Razer BlackShark V3 X HyperSpeed: feature report 07, [62] XOR of bytes 3-60
        static int turn;
        static byte[] V3XAsk(byte cmd)
        {
            var q = new byte[64];
            q[0] = 7; q[2] = (byte)(1 + System.Threading.Interlocked.Increment(ref turn) % 200); q[6] = 2; q[7] = 7; q[8] = cmd;
            for (int i = 3; i <= 60; i++) q[62] ^= q[i];
            return q;
        }
        static bool V3XAllowed(byte[] q) { return Len(q, 64) && q[0] == 7 && q[6] == 2 && q[7] == 7 && (q[8] == 0x80 || q[8] == 0x84); }
        static byte[] V3XOnce(Ask ask, byte cmd, ref bool failed)
        {
            var q = V3XAsk(cmd);
            bool bad = false;
            var r = ask(q, delegate (byte[] x)
            {
                if (!Len(x, 11) || x[0] != 7 || x[2] != q[2] || x[7] != 7 || x[8] != cmd || x[6] < 2 || x[1] == 0) return false;
                if (x[1] > 2) bad = true;
                return x[1] <= 2 && x[10] <= 100;
            }, 300);
            failed |= bad;
            return r;
        }
        static Reading V3X(Ask ask)
        {
            bool failed = false;
            var b = V3XOnce(ask, 0x80, ref failed) ?? V3XOnce(ask, 0x80, ref failed);
            if (b == null) return failed ? new Reading { Off = true } : null;
            var c = V3XOnce(ask, 0x84, ref failed);
            return new Reading { Level = b[10], Charging = c != null && c[10] == 1 };
        }
    }
}
