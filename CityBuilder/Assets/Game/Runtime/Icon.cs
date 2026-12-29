using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;

namespace Flutwerk
{
    // Gezeichnete Symbole auf einem 24er-Raster. Ebenen sind mit | getrennt: F Farbe Pfad (Fläche) oder S Farbe Breite Pfad (Linie).
    // Pfade kennen M L H V C Q Z (absolut), O x y r (Kreis) und R x y b h r (abgerundetes Rechteck). Farbe c ist die Schriftfarbe.
    public sealed class Icon:VisualElement
    {
        static readonly Dictionary<string,string> art=new Dictionary<string,string>{
            ["search"]="S c 2.4 O 10 10 6.7|S c 2.8 M15 15 L21 21",
            ["cursor"]="F c M5 3 L19.5 12 L12.7 13.3 L16.2 20 L13.3 21.4 L9.9 14.7 L5 19 Z",
            ["road"]="F #7f8da0 M8.8 3 L15.2 3 L21.5 21 L2.5 21 Z|F #ffffff M11.5 4.4 L12.5 4.4 L12.7 7.6 L11.3 7.6 Z|F #ffffff M11.2 9.8 L12.8 9.8 L13.1 13.8 L10.9 13.8 Z|F #ffffff M10.7 16 L13.3 16 L13.7 20.4 L10.3 20.4 Z",
            ["zone"]="F #6bcf73 R3 3 8.2 8.2 1.6|F #53a7f2 R12.8 3 8.2 8.2 1.6|F #f2bd4a R3 12.8 8.2 8.2 1.6|F #b08cf0 R12.8 12.8 8.2 8.2 1.6",
            ["district"]="F #57c7b8 M3 6 L9 3.5 L15 6 L21 3.5 L21 18 L15 20.5 L9 18 L3 20.5 Z|S #17324a 1.3 M9 3.8 L9 17.8|S #17324a 1.3 M15 6.2 L15 20",
            ["energie"]="F #ffcf4a M13.6 2 L5 13.4 L11 13.4 L9.4 22 L19 9.6 L12.9 9.6 Z",
            ["wasser"]="F #52b9f7 M12 2.4 C12 2.4 5 10.4 5 15 C5 19 8.1 21.6 12 21.6 C15.9 21.6 19 19 19 15 C19 10.4 12 2.4 12 2.4 Z|S #e8f7ff 1.5 M8.2 15 C8.4 17 9.6 18.3 11.4 18.6",
            ["sewage"]="F #b58f63 M12 2.4 C12 2.4 5 10.4 5 15 C5 19 8.1 21.6 12 21.6 C15.9 21.6 19 19 19 15 C19 10.4 12 2.4 12 2.4 Z|S #f3e3cc 1.6 M7.5 14 C9 12.6 10.5 15.4 12 14 C13.5 12.6 15 15.4 16.5 14|S #f3e3cc 1.6 M8 17.6 C9.4 16.2 10.6 19 12 17.6 C13.4 16.2 14.6 19 16 17.6",
            ["muell"]="F #a9b7c6 M5.5 8 L18.5 8 L17.3 21.4 L6.7 21.4 Z|F #cfd9e4 R4 4.8 16 2.4 1|F #cfd9e4 R9 2.6 6 2.4 1|S #46566a 1.4 M9.6 10.6 L10 18.8|S #46566a 1.4 M14.4 10.6 L14 18.8",
            ["gesundheit"]="F #f0655c M9 3 L15 3 L15 9 L21 9 L21 15 L15 15 L15 21 L9 21 L9 15 L3 15 L3 9 L9 9 Z",
            ["bildung"]="F #7fb4ff M12 4 L23 9.4 L12 14.8 L1 9.4 Z|F #4f86d9 M5.6 12.8 L12 16 L18.4 12.8 L18.4 17.2 C16.8 19 14.4 20 12 20 C9.6 20 7.2 19 5.6 17.2 Z|S #ffd36b 1.5 M21 10.6 L21 17",
            ["sicherheit"]="F #4f7fe0 M12 2.2 L20.4 5.2 L20.4 11.4 C20.4 16.4 17 20 12 21.8 C7 20 3.6 16.4 3.6 11.4 L3.6 5.2 Z|F #ffd36b M12 6.4 L13.6 9.9 L17.4 10.3 L14.6 12.9 L15.4 16.6 L12 14.7 L8.6 16.6 L9.4 12.9 L6.6 10.3 L10.4 9.9 Z",
            ["verkehr"]="F #f2a33c R3.5 4 17 14.4 2.6|F #22384d R5.6 6.4 12.8 5.8 1|F #fff4d8 O7.4 15.4 1.2|F #fff4d8 O16.6 15.4 1.2|F #22384d R5.4 18 3 3 1|F #22384d R15.6 18 3 3 1",
            ["parks"]="F #8a6a4a R10.8 15 2.4 7 .6|F #5cc06a O12 8.4 6.2|F #7ad884 O9.8 6.8 3|F #4aa65a O15.6 12 3.6|F #4aa65a O8.2 12.2 3.6",
            ["gross"]="F #e9c46a M12 1.8 L14 8 L16.4 8 L16.4 19 L7.6 19 L7.6 8 L10 8 Z|F #c99a3e R4.4 18.6 15.2 3 .6|F #6b4e1c R10.8 11.4 2.4 5 .4",
            ["land"]="F #8f7a62 M2 20.5 L9 6 L13.4 14 L15.6 10.6 L22 20.5 Z|F #f4f7fa M9 6 L11.4 10.4 L9.2 11.6 L7 10.2 Z|F #6fbf6a M2 20.5 C6 17.4 9 19.4 12 18.4 C16 17.2 19 18.4 22 20.5 Z",
            ["remove"]="F #f2b13c M8 5 L14.4 5 L16.4 12 L16.4 15.4 L4 15.4 L4 11 L7.4 11 Z|F #22384d M9.6 6.8 L13 6.8 L14 11 L9.6 11 Z|F #4a5a6d R3 15.8 14.6 5 2.5|F #cfd9e4 O5.8 18.3 1.2|F #cfd9e4 O10.3 18.3 1.2|F #cfd9e4 O14.8 18.3 1.2|F #cfd9e4 M18.6 9 L20.4 9 L20.4 17.6 L22.6 20.8 L18.6 20.8 Z",
            ["view"]="F c M12 5 C6.6 5 2.8 9 1.2 12 C2.8 15 6.6 19 12 19 C17.4 19 21.2 15 22.8 12 C21.2 9 17.4 5 12 5 Z|F #1c2a3c O12 12 4.4|F #45baf2 O12 12 2.4",
            ["progress"]="F #f7c64b M12 1.8 L15.1 8.3 L22.2 9.2 L17 14.1 L18.3 21.1 L12 17.7 L5.7 21.1 L7 14.1 L1.8 9.2 L8.9 8.3 Z",
            ["money"]="F #d79a2b O12 12.6 9.6|F #f7c64b O12 11.6 9.4|S #8a5f12 1.9 M15.6 8 C14.6 6.8 13.4 6.5 12.6 6.5 C9.9 6.5 8.5 8.8 8.5 11.6 C8.5 14.4 9.9 16.7 12.6 16.7 C13.4 16.7 14.6 16.4 15.6 15.2|S #8a5f12 1.7 M6.8 10.4 L13 10.4|S #8a5f12 1.7 M6.8 13 L13 13",
            ["stats"]="F #6bcf73 R3 12 4.4 9 1|F #53a7f2 R9.8 7 4.4 14 1|F #f2bd4a R16.6 3 4.4 18 1",
            ["lines"]="S #f2a33c 2.4 M5 19 C5 12 19 13 19 5|F #ffffff O5 19 2.9|F #ffffff O19 5 2.9|F #ffffff O12 12.4 2.3|F #f2a33c O5 19 1.4|F #f2a33c O19 5 1.4",
            ["policy"]="F #dfe8f1 R4.6 2.6 14.8 18.8 1.6|S #50627a 1.5 M7.8 7.4 L16.2 7.4|S #50627a 1.5 M7.8 11 L16.2 11|S #50627a 1.5 M7.8 14.6 L12 14.6|F #e0574e O15.8 17.2 2.6",
            ["advice"]="F c M12 2.4 C8 2.4 5.6 5.4 5.6 9 L5.6 14 L3.4 17.4 L20.6 17.4 L18.4 14 L18.4 9 C18.4 5.4 16 2.4 12 2.4 Z|F c M9.4 18.8 L14.6 18.8 C14.4 20.6 13.4 21.6 12 21.6 C10.6 21.6 9.6 20.6 9.4 18.8 Z",
            ["photo"]="F c M8.4 4.4 L15.6 4.4 L17 6.8 L20.4 6.8 C21.4 6.8 22 7.4 22 8.4 L22 18 C22 19 21.4 19.6 20.4 19.6 L3.6 19.6 C2.6 19.6 2 19 2 18 L2 8.4 C2 7.4 2.6 6.8 3.6 6.8 L7 6.8 Z|F #1c2a3c O12 13 4.4|F c O12 13 2.4",
            ["undo"]="S c 2.4 M4.6 9.4 L14.4 9.4 C17.6 9.4 19.8 11.6 19.8 14.4 C19.8 17.2 17.6 19.4 14.4 19.4 L8.4 19.4|F c M9.4 3.4 L9.4 15.4 L2.4 9.4 Z",
            ["menu"]="F c R3 5 18 2.6 1.2|F c R3 10.7 18 2.6 1.2|F c R3 16.4 18 2.6 1.2",
            ["pause"]="F c R6 4.6 4.2 14.8 1|F c R13.8 4.6 4.2 14.8 1",
            ["play1"]="F c M7.4 4.2 L19 12 L7.4 19.8 Z",
            ["play2"]="F c M3.4 5 L12 12 L3.4 19 Z|F c M12 5 L20.6 12 L12 19 Z",
            ["play3"]="F c M1.4 5.6 L8.4 12 L1.4 18.4 Z|F c M8.4 5.6 L15.4 12 L8.4 18.4 Z|F c M15.4 5.6 L22.4 12 L15.4 18.4 Z",
            ["people"]="F c O8.6 7.8 3.8|F c M1.8 19.6 C1.8 15.4 4.6 13.2 8.6 13.2 C12.6 13.2 15.4 15.4 15.4 19.6 Z|F #9db4cc O17 9 3|F #9db4cc M16.8 13.6 C20 13.4 22.4 15.4 22.4 19.6 L17 19.6 C17 17 16.4 15.2 15 14 Z",
            ["happy"]="F #6fd67b O12 12 9.6|F #1c3a2a O8.6 9.8 1.4|F #1c3a2a O15.4 9.8 1.4|S #1c3a2a 1.8 M7.4 14 C8.8 17.4 15.2 17.4 16.6 14",
            ["neutral"]="F #f7c64b O12 12 9.6|F #4a3710 O8.6 9.8 1.4|F #4a3710 O15.4 9.8 1.4|S #4a3710 1.8 M8 15.6 L16 15.6",
            ["sad"]="F #f0655c O12 12 9.6|F #481712 O8.6 9.8 1.4|F #481712 O15.4 9.8 1.4|S #481712 1.8 M7.6 17 C9 13.8 15 13.8 16.4 17",
            ["sun"]="F #ffce4f O12 12 4.8|S #ffce4f 2 M12 2 L12 4.6|S #ffce4f 2 M12 19.4 L12 22|S #ffce4f 2 M2 12 L4.6 12|S #ffce4f 2 M19.4 12 L22 12|S #ffce4f 2 M4.9 4.9 L6.8 6.8|S #ffce4f 2 M17.2 17.2 L19.1 19.1|S #ffce4f 2 M4.9 19.1 L6.8 17.2|S #ffce4f 2 M17.2 6.8 L19.1 4.9",
            ["moon"]="F #cfe0ff M15.6 2.8 C10 3.4 5.8 7.4 5.8 12.8 C5.8 17.6 9.6 21.4 14.4 21.4 C16.6 21.4 18.8 20.6 20.2 19 C14.4 18.8 11 15.4 11 10.8 C11 7.6 12.8 4.6 15.6 2.8 Z",
            ["cloud"]="F #d7e2ee M7 18.6 C4 18.6 1.8 16.6 1.8 13.8 C1.8 11.2 3.8 9.4 6.2 9.2 C7 6.4 9.4 4.8 12.2 4.8 C15.6 4.8 18.2 7 18.6 10.2 C20.8 10.4 22.4 12.2 22.4 14.4 C22.4 16.8 20.6 18.6 18 18.6 Z",
            ["rain"]="F #b7c8da M7 14.6 C4 14.6 1.8 13 1.8 10.4 C1.8 8 3.8 6.4 6.2 6.2 C7 3.6 9.4 2.2 12.2 2.2 C15.6 2.2 18.2 4.2 18.6 7.2 C20.8 7.4 22.4 9 22.4 11 C22.4 13.2 20.6 14.6 18 14.6 Z|S #52b9f7 2 M8 16.6 L6.6 20.8|S #52b9f7 2 M12.6 16.6 L11.2 20.8|S #52b9f7 2 M17.2 16.6 L15.8 20.8",
            ["storm"]="F #93a7bd M7 14.6 C4 14.6 1.8 13 1.8 10.4 C1.8 8 3.8 6.4 6.2 6.2 C7 3.6 9.4 2.2 12.2 2.2 C15.6 2.2 18.2 4.2 18.6 7.2 C20.8 7.4 22.4 9 22.4 11 C22.4 13.2 20.6 14.6 18 14.6 Z|F #ffcf4a M13.4 12 L8.6 17.6 L11.6 17.6 L10 22.4 L16 16 L12.8 16 Z",
            ["snow"]="S #cfeaff 1.9 M12 2.4 L12 21.6|S #cfeaff 1.9 M3.7 7.2 L20.3 16.8|S #cfeaff 1.9 M20.3 7.2 L3.7 16.8|S #cfeaff 1.5 M9.6 4 L12 6.2 L14.4 4|S #cfeaff 1.5 M9.6 20 L12 17.8 L14.4 20",
            ["tide"]="S #52b9f7 2.4 M2 8.6 C4.6 5.4 7.4 5.4 10 8.6 C12.6 11.8 15.4 11.8 18 8.6 C19.4 6.9 20.8 6.2 22 6.2|S #2f8fd6 2.4 M2 15.8 C4.6 12.6 7.4 12.6 10 15.8 C12.6 19 15.4 19 18 15.8 C19.4 14.1 20.8 13.4 22 13.4",
            ["up"]="F #6fd67b M12 5 L20 17 L4 17 Z",["down"]="F #f0655c M12 19 L4 7 L20 7 Z",["flat"]="F #93a5ba R4 10.4 16 3.2 1.4",
            ["close"]="S c 2.6 M5.6 5.6 L18.4 18.4|S c 2.6 M18.4 5.6 L5.6 18.4",
            ["plus"]="S c 2.6 M12 5 L12 19|S c 2.6 M5 12 L19 12",["minus"]="S c 2.6 M5 12 L19 12",
            ["lock"]="F #cfd9e4 R5 10.4 14 10.8 1.8|S #cfd9e4 2.2 M8 10.6 L8 7.4 C8 4.8 9.6 3.2 12 3.2 C14.4 3.2 16 4.8 16 7.4 L16 10.6|F #33455a O12 15.6 1.7",
            ["check"]="S #6fd67b 3 M4.4 12.8 L9.8 18 L19.8 6.4",
            ["R"]="F #6bcf73 M12 3 L22 12 L19.2 12 L19.2 21 L4.8 21 L4.8 12 L2 12 Z|F #1f4a2a R10 14.4 4 6.6 .4",
            ["C"]="F #53a7f2 M4 4 L20 4 L22 10 L2 10 Z|F #2f7fc8 R4 10 16 11 .6|F #dff0ff R6 12.6 5.6 5 .4|F #dff0ff R13.6 12.6 4.2 8.4 .4",
            ["I"]="F #f2bd4a M3 21 L3 10.6 L8.6 14 L8.6 10.6 L14.2 14 L14.2 3 L18.4 3 L19.4 21 Z|F #6b4e1c R6 16.6 2.6 2.4 .2|F #6b4e1c R11 16.6 2.6 2.4 .2",
            ["O"]="F #b08cf0 R5 2.8 14 18.4 1.2|F #3b2a66 R8 5.6 3 2.6 .3|F #3b2a66 R13 5.6 3 2.6 .3|F #3b2a66 R8 10.2 3 2.6 .3|F #3b2a66 R13 10.2 3 2.6 .3|F #3b2a66 R10.4 15.4 3.2 5.8 .3",
            ["fire"]="F #f0763a M12.4 1.8 C13 6 18.8 8.6 18.8 14.4 C18.8 18.8 15.8 21.8 12 21.8 C8.2 21.8 5.2 18.8 5.2 14.6 C5.2 11.6 6.8 9.6 8 8.2 C8.4 10 9.2 11 10.2 11.4 C10 7.6 10.6 4 12.4 1.8 Z|F #ffd65c M12.2 12 C13 14 15.2 14.8 15.2 17.4 C15.2 19.4 13.8 20.6 12 20.6 C10.2 20.6 8.8 19.4 8.8 17.6 C8.8 15.2 11.4 14.4 12.2 12 Z",
            ["flood"]="F #dfe8f1 M12 2.6 L20 9.4 L18.2 9.4 L18.2 14 L5.8 14 L5.8 9.4 L4 9.4 Z|S #52b9f7 2.2 M2 16.4 C4 14.4 6 14.4 8 16.4 C10 18.4 12 18.4 14 16.4 C16 14.4 18 14.4 22 16.6|S #52b9f7 2.2 M2 20.6 C4 18.6 6 18.6 8 20.6 C10 22.6 12 22.6 14 20.6 C16 18.6 18 18.6 22 20.8",
            ["noroad"]="F #7f8da0 M9 4 L15 4 L20 20.6 L4 20.6 Z|S #f0655c 3 M3.4 3.4 L20.6 20.6",
            ["straight"]="S c 2.8 M4 20 L20 4",["curve"]="S c 2.8 M4 20 C4 9 10 4 20 4",
            ["upgrade"]="S c 2.6 M12 20.4 L12 6|F c M12 2.4 L19 11 L5 11 Z",
            ["junction"]="S c 3.4 M12 2.6 L12 21.4|S c 3.4 M2.6 12 L21.4 12|F #f7c64b O12 12 3.2",
            ["magnet"]="S c 4 M6 3.6 L6 12 C6 16 8.6 18.6 12 18.6 C15.4 18.6 18 16 18 12 L18 3.6|S #f0655c 4 M6 3.4 L6 6.6|S #f0655c 4 M18 3.4 L18 6.6",
            ["angle"]="S c 2.4 M20.4 19.6 L3.6 19.6 L15.8 5|S #45baf2 2 M12.6 19 C12.6 15.8 11.6 13.8 9.8 12.4",
            ["grid"]="S c 1.8 M3 8.6 L21 8.6|S c 1.8 M3 15.4 L21 15.4|S c 1.8 M8.6 3 L8.6 21|S c 1.8 M15.4 3 L15.4 21",
            ["brush"]="F c O12 12 4|S c 1.8 O12 12 8.6",["raise"]="F #6fbf6a M2 20 C7 20 8 11 12 11 C16 11 17 20 22 20 Z|F c M12 2 L16 7.4 L8 7.4 Z",
            ["lower"]="F #8f7a62 M2 11 C7 11 8 20 12 20 C16 20 17 11 22 11 L22 22 L2 22 Z|F c M12 10 L16 4.6 L8 4.6 Z",["smooth"]="F #6fbf6a M2 21 L2 16 C8 14 16 18 22 15.4 L22 21 Z|S c 2 M4 9.4 L20 9.4",
            ["dehome"]="S c 2 R4 4 16 16 2|S #f0655c 2.4 M7.6 7.6 L16.4 16.4",
            ["low"]="F c M3 13 L8 8.6 L13 13 L13 20 L3 20 Z|F c M14 15 L18 11.4 L22 15 L22 20 L14 20 Z",["high"]="F c R3 8 7 13 .8|F c R11.4 3 6 18 .8|F c R18.6 11 3.4 10 .6",
            ["tram"]="F #e0574e R5 5 14 14 2.4|F #22384d R7 7.4 10 5 .8|S c 1.7 M9 2.2 L15 2.2|S c 1.7 M12 2.4 L12 5|F #fff4d8 O8.4 15.8 1.1|F #fff4d8 O15.6 15.8 1.1|S c 1.8 M7 19 L5 22|S c 1.8 M17 19 L19 22",
            ["ferry"]="F #dfe8f1 R7 5.4 10 5 .8|F #53a7f2 M2.6 11.4 L21.4 11.4 L18.4 17.4 L5.6 17.4 Z|S #52b9f7 2 M2 20.6 C4 18.8 6 18.8 8 20.6 C10 22.2 12 22.2 14 20.6 C16 18.8 18 18.8 22 20.8|F #f2a33c R10.6 2 2.8 3.6 .4",
            ["car"]="F c M4 15.6 L4 11.6 L6.4 10.6 L8.6 6.4 L16 6.4 L18.6 10.6 L20.6 11.6 L20.6 15.6 Z|F #22384d O8 16.4 2.4|F #22384d O16.8 16.4 2.4",
            ["gear"]="S c 3 O12 12 5|S c 3 M12 2.4 L12 5|S c 3 M12 19 L12 21.6|S c 3 M2.4 12 L5 12|S c 3 M19 12 L21.6 12|S c 3 M5.2 5.2 L7 7|S c 3 M17 17 L18.8 18.8|S c 3 M5.2 18.8 L7 17|S c 3 M17 7 L18.8 5.2",
            ["save"]="F c M4 3.4 L17 3.4 L20.6 7 L20.6 20.6 L4 20.6 Z|F #1c2a3c R7.4 4.6 8 4.8 .4|F #1c2a3c R7 12.6 10.4 7 .4",
            ["load"]="F c M2.6 5 L9.4 5 L11.6 7.6 L20.4 7.6 L20.4 10 L2.6 10 Z|F c M2.6 11.2 L22 11.2 L19.6 20 L2.6 20 Z",
            ["help"]="S c 2.6 M8 8.6 C8 5.8 9.8 4.2 12.2 4.2 C14.8 4.2 16.4 5.8 16.4 8 C16.4 11.4 12.2 11.2 12.2 15|F c O12.2 19.4 1.7",
            ["exit"]="S c 2.2 M13 3.6 L4.6 3.6 L4.6 20.4 L13 20.4|S c 2.4 M9.6 12 L18 12|F c M16 7.4 L22 12 L16 16.6 Z",
            ["new"]="F c R2.6 10 5 11 .6|F c R9 5 6 16 .6|F #45baf2 M19 6 L21 6 L21 9 L24 9 L24 11 L21 11 L21 14 L19 14 L19 11 L16 11 L16 9 L19 9 Z",
            ["arrow"]="F c M8 4.4 L17 12 L8 19.6 Z",["dice"]="F c R3.4 3.4 17.2 17.2 3|F #1c2a3c O8.4 8.4 1.7|F #1c2a3c O15.6 15.6 1.7|F #1c2a3c O15.6 8.4 1.7|F #1c2a3c O8.4 15.6 1.7",
            ["value"]="F #6bcf73 M12 2 L21 9 L18 9 L18 14 L6 14 L6 9 L3 9 Z|F #f7c64b O8 19 2.6|F #f7c64b O16 19 2.6|F #f7c64b O12 17.6 2.6",
            ["smoke"]="F #a9b7c6 O8 8 4.6|F #8fa0b2 O14.6 6.6 4|F #c3cfdb O12 11.6 4|F #6a7b8e R8 15 7 6.4 .8",
            ["noise"]="F c M3 9 L7.4 9 L13 4 L13 20 L7.4 15 L3 15 Z|S c 2 M16 8.4 C17.6 10.4 17.6 13.6 16 15.6|S c 2 M18.8 5.8 C22 9.2 22 14.8 18.8 18.2",
            ["work"]="F #c99a3e R2.8 7.6 18.4 12.6 1.6|S #c99a3e 2 M8.6 7.4 L8.6 4.6 L15.4 4.6 L15.4 7.4|F #6b4e1c R2.8 12 18.4 1.8 0|F #f7e3b0 R10.6 11.2 2.8 3.6 .4"
        };
        static readonly Dictionary<string,Layer[]> parsed=new Dictionary<string,Layer[]>();
        sealed class Layer{public bool Fill,Inherit;public Color Color;public float Width;public List<(char op,float[] v)> Path=new List<(char,float[])>();}
        string key;
        public string Key{get=>key;set{if(key==value)return;key=value;MarkDirtyRepaint();}}
        public static bool Has(string key)=>art.ContainsKey(key);
        public Icon(string name,float size=24){
            key=name;pickingMode=PickingMode.Ignore;style.width=size;style.height=size;style.flexShrink=0;
            generateVisualContent+=Draw;
        }
        static Layer[] Parse(string name){
            if(parsed.TryGetValue(name,out var result))return result;
            var list=new List<Layer>();
            foreach(var part in (art.TryGetValue(name,out var code)?code:art["help"]).Split('|')){
                var t=part.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);
                var layer=new Layer{Fill=t[0]=="F",Inherit=t[1]=="c"};
                if(!layer.Inherit)ColorUtility.TryParseHtmlString(t[1],out layer.Color);
                int i=2;if(!layer.Fill)layer.Width=Number(t[i++]);
                char op='M';var numbers=new List<float>();
                void Flush(){if(numbers.Count>0||op=='Z')layer.Path.Add((op,numbers.ToArray()));numbers.Clear();}
                for(bool first=true;i<t.Length;i++,first=false){
                    string token=t[i];
                    if(char.IsLetter(token[0])){if(!first)Flush();op=token[0];token=token.Substring(1);if(token=="")continue;}
                    numbers.Add(Number(token));
                }
                Flush();list.Add(layer);
            }
            return parsed[name]=list.ToArray();
        }
        static float Number(string s)=>float.Parse(s,CultureInfo.InvariantCulture);
        void Draw(MeshGenerationContext context){
            var r=contentRect;if(r.width<=0||string.IsNullOrEmpty(key))return;
            float k=Mathf.Min(r.width,r.height)/24;var origin=new Vector2(r.x+(r.width-24*k)/2,r.y+(r.height-24*k)/2);
            var pen=context.painter2D;pen.lineCap=LineCap.Round;pen.lineJoin=LineJoin.Round;
            Vector2 P(float x,float y)=>origin+new Vector2(x,y)*k;
            foreach(var layer in Parse(key)){
                var color=layer.Inherit?resolvedStyle.color:layer.Color;
                pen.BeginPath();var at=Vector2.zero;
                foreach(var (op,v) in layer.Path)switch(op){
                    case 'M':at=P(v[0],v[1]);pen.MoveTo(at);break;
                    case 'L':at=P(v[0],v[1]);pen.LineTo(at);break;
                    case 'C':at=P(v[4],v[5]);pen.BezierCurveTo(P(v[0],v[1]),P(v[2],v[3]),at);break;
                    case 'Q':at=P(v[2],v[3]);pen.QuadraticCurveTo(P(v[0],v[1]),at);break;
                    case 'Z':pen.ClosePath();break;
                    case 'O':pen.MoveTo(P(v[0]+v[2],v[1]));pen.Arc(P(v[0],v[1]),v[2]*k,0,360);pen.ClosePath();break;
                    case 'R':
                        float x=v[0],y=v[1],w=v[2],h=v[3],c=Mathf.Min(v[4],Mathf.Min(w,h)/2);
                        pen.MoveTo(P(x+c,y));pen.LineTo(P(x+w-c,y));pen.QuadraticCurveTo(P(x+w,y),P(x+w,y+c));
                        pen.LineTo(P(x+w,y+h-c));pen.QuadraticCurveTo(P(x+w,y+h),P(x+w-c,y+h));
                        pen.LineTo(P(x+c,y+h));pen.QuadraticCurveTo(P(x,y+h),P(x,y+h-c));
                        pen.LineTo(P(x,y+c));pen.QuadraticCurveTo(P(x,y),P(x+c,y));pen.ClosePath();break;
                }
                if(layer.Fill){pen.fillColor=color;pen.Fill(FillRule.NonZero);}
                else{pen.strokeColor=color;pen.lineWidth=layer.Width*k;pen.Stroke();}
            }
        }
    }
}
