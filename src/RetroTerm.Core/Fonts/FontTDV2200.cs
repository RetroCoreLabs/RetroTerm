//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

// ND320 is the product number of the Tandberg TDV 2200/9 S terminal. 8085-based 
// http://www.ndwiki.org/wiki/ND320
// http://www.ndwiki.org/wiki/File:Tdv_2200_9_s_configuration_3_IMG_20210405_133357434.jpg <== SEE COLOURS
// http://www.ndwiki.org/images/c/cf/Tdv_2200_9_s_configuration_3_IMG_20210405_133357434.jpg
// https://sites.google.com/site/tingox/tdv2200



namespace RetroTerm.Core.Fonts
{
    public class FontTDV2200 : FontBase
    {

        public FontTDV2200()
        {
            // Size of the glyph
            Height = 16;
            HeightToUse = 14;
            Width = 8;
            stretchY = 1;
            IncludeBlankSpace = true;

            // TDV 2200/9 S Character Sets (per ND User's Guide)
            // fontNumOffset[0,1] = Character set 1 (Main set) - 95 standard alphanumeric characters
            // fontNumOffset[2] = Character set 2 (ESC A) - Greek alphabet, mathematical characters, graphic symbols
            // fontNumOffset[3] = Character set 3 (ESC 0) - Subscripts, superscripts, special characters
            // fontNumOffset[4] = Character set 4 - Control codes for transparent mode display
            //
            // NOTE: TDV2115 uses DIFFERENT character sets (line drawing at set 2).
            // This font is specifically for TDV2200 which has Greek/Math at set 2.

            // Sets 5 to 7 and set 1 reach the ROM's pages 2 and 3 (glyphs 200h-3FFh), which only
            // ESC E to ESC L show (U93 2A16; TDV2200Emulator.WriteGraphicPageCharacter). A cell
            // keeps its set in three bits (TerminalCell.FontNumber, 0-7), so the last quarter
            // (380h-3FFh) goes in set 1: the TDV 2200 writes text as set 0 and never used set 1
            // for anything but a copy of set 0 (12 December 2026).
            fontNumOffset = new ushort[]
            {
                0,
                896,
                128,
                256,
                384,
                512,
                640,
                768
            };

            // The TDV2200 ROM glyph bitmaps, one row of bits per scan line.
            // Geometry:
            //  - Each glyph starts at x+1, y+2 within its cell.
            //  - Each glyph is 10 bits wide and 8 rows tall.
            //  - The table holds 1024 glyphs, 000h-3FFh, the whole of U63.
            glyphs = new ushort[]
                    {
// Character 0x000
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x001
//         
//  X   X  
//         
//   XXX   
//  X   X  
// X     X 
// XXXXXXX 
// X     X 
// X     X 
// X     X 
//         
//         
//         
//         
//         
//         
0x0000, 0x0044, 0x0000, 0x0038, 0x0044, 0x0082, 0x00FE, 0x0082, 0x0082, 0x0082, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x002
//    X    
//   X X   
//    X    
//   XXX   
//  X   X  
// X     X 
// XXXXXXX 
// X     X 
// X     X 
// X     X 
//         
//         
//         
//         
//         
//         
0x0010, 0x0028, 0x0010, 0x0038, 0x0044, 0x0082, 0x00FE, 0x0082, 0x0082, 0x0082, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x003
//    XX   
//    X    
//   X     
// XXXXX   
// X       
// X       
// XXXXX   
// X       
// X       
// XXXXX   
//         
//         
//         
//         
//         
//         
0x0018, 0x0010, 0x0020, 0x00F8, 0x0080, 0x0080, 0x00F8, 0x0080, 0x0080, 0x00F8, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x004
//         
//  X   X  
//         
// X     X 
// X     X 
// X     X 
// X     X 
// X     X 
// X     X 
//  XXXXX  
//         
//         
//         
//         
//         
//         
0x0000, 0x0044, 0x0000, 0x0082, 0x0082, 0x0082, 0x0082, 0x0082, 0x0082, 0x007C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x005
//         
//  XXXXXX 
// X  X    
// X  X    
// X  X    
// XXXXXXX 
// X  X    
// X  X    
// X  X    
// X  XXXX 
//         
//         
//         
//         
//         
//         
0x0000, 0x007E, 0x0090, 0x0090, 0x0090, 0x00FE, 0x0090, 0x0090, 0x0090, 0x009E, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x006
//         
//  XXXXX  
// X     X 
// X    XX 
// X   X X 
// X  X  X 
// X X   X 
// XX    X 
// X     X 
//  XXXXX  
//         
//         
//         
//         
//         
//         
0x0000, 0x007C, 0x0082, 0x0086, 0x008A, 0x0092, 0x00A2, 0x00C2, 0x0082, 0x007C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x007
//         
//  XX XXX 
// X  X    
// X  X    
// X  X    
// X  XXXX 
// X  X    
// X  X    
// X  X    
//  XX XXX 
//         
//         
//         
//         
//         
//         
0x0000, 0x006E, 0x0090, 0x0090, 0x0090, 0x009E, 0x0090, 0x0090, 0x0090, 0x006E, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x008
//         
//  X  X   
//         
//         
//  XXXX   
// X    X  
// X    X  
// X    X  
// X    X  
//  XXXX   
//         
//         
//         
//         
//         
//         
0x0000, 0x0048, 0x0000, 0x0000, 0x0078, 0x0084, 0x0084, 0x0084, 0x0084, 0x0078, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x009
//         
//   XXXX  
//  X    X 
// X       
// X       
// X       
// X       
// X       
//  X    X 
//   XXXX  
//    X    
//     X   
//      X  
//    XX   
//         
//         
0x0000, 0x003C, 0x0042, 0x0080, 0x0080, 0x0080, 0x0080, 0x0080, 0x0042, 0x003C, 0x0010, 0x0008, 0x0004, 0x0018, 0x0000, 0x0000, 
// Character 0x00A
//         
//  X  X   
//         
//         
// X    X  
// X    X  
// X    X  
// X    X  
// X   XX  
//  XXX X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0048, 0x0000, 0x0000, 0x0084, 0x0084, 0x0084, 0x0084, 0x008C, 0x0074, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x00B
// XX      
//  X      
//   X     
//         
// X    X  
// X    X  
// X    X  
// X    X  
// X   XX  
//  XXX X  
//         
//         
//         
//         
//         
//         
0x00C0, 0x0040, 0x0020, 0x0000, 0x0084, 0x0084, 0x0084, 0x0084, 0x008C, 0x0074, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x00C
//         
//         
//         
//         
//  XXX    
// X   X   
// X       
// X       
// X   X   
//  XXX    
//   X     
//    X    
//     X   
//   XX    
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0070, 0x0088, 0x0080, 0x0080, 0x0088, 0x0070, 0x0020, 0x0010, 0x0008, 0x0030, 0x0000, 0x0000, 
// Character 0x00D
//         
//         
//  XXXX   
// X    X  
// X    X  
// X  XX   
// X    X  
// X    X  
// X    X  
// X XXX   
// X       
// X       
// X       
//         
//         
//         
0x0000, 0x0000, 0x0078, 0x0084, 0x0084, 0x0098, 0x0084, 0x0084, 0x0084, 0x00B8, 0x0080, 0x0080, 0x0080, 0x0000, 0x0000, 0x0000, 
// Character 0x00E
//         
//         
//  X    X 
//         
// XX   XX 
//  X    X 
//  X    X 
//  X    X 
//  X    X 
// XXX   X 
//       X 
//    X  X 
//     XX  
//         
//         
//         
0x0000, 0x0000, 0x0042, 0x0000, 0x00C6, 0x0042, 0x0042, 0x0042, 0x0042, 0x00E2, 0x0002, 0x0012, 0x000C, 0x0000, 0x0000, 0x0000, 
// Character 0x00F
//  XX   X 
// X  X  X 
// X   XX  
//         
// X XXX   
// XX   X  
// X    X  
// X    X  
// X    X  
// X    X  
//         
//         
//         
//         
//         
//         
0x0062, 0x0092, 0x008C, 0x0000, 0x00B8, 0x00C4, 0x0084, 0x0084, 0x0084, 0x0084, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x010
//         
//         
//         
//         
// XXX XX  
//    X  X 
//  XXXXXX 
// X  X    
// X  X  X 
//  XX XX  
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x00EC, 0x0012, 0x007E, 0x0090, 0x0092, 0x006C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x011
//         
//  X   X  
//         
//         
//  XXXX   
//      X  
//  XXXXX  
// X    X  
// X    X  
//  XXXX X 
//         
//         
//         
//         
//         
//         
0x0000, 0x0044, 0x0000, 0x0000, 0x0078, 0x0004, 0x007C, 0x0084, 0x0084, 0x007A, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x012
// XX      
//  X      
//   X     
//         
//  XXXX   
//      X  
//  XXXXX  
// X    X  
// X    X  
//  XXXX X 
//         
//         
//         
//         
//         
//         
0x00C0, 0x0040, 0x0020, 0x0000, 0x0078, 0x0004, 0x007C, 0x0084, 0x0084, 0x007A, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x013
//     XX  
//     X   
//    X    
//         
//  XXXX   
//      X  
//  XXXXX  
// X    X  
// X    X  
//  XXXX X 
//         
//         
//         
//         
//         
//         
0x000C, 0x0008, 0x0010, 0x0000, 0x0078, 0x0004, 0x007C, 0x0084, 0x0084, 0x007A, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x014
//   X     
//  X X    
// X   X   
//         
//  XXXX   
//      X  
//  XXXXX  
// X    X  
// X    X  
//  XXXX X 
//         
//         
//         
//         
//         
//         
0x0020, 0x0050, 0x0088, 0x0000, 0x0078, 0x0004, 0x007C, 0x0084, 0x0084, 0x007A, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x015
//  XX   X 
// X  X  X 
// X   XX  
//         
//  XXXX   
//      X  
//  XXXXX  
// X    X  
// X    X  
//  XXXX X 
//         
//         
//         
//         
//         
//         
0x0062, 0x0092, 0x008C, 0x0000, 0x0078, 0x0004, 0x007C, 0x0084, 0x0084, 0x007A, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x016
//   XX    
//  X  X   
//   XX    
//         
//  XXXX   
//      X  
//  XXXXX  
// X    X  
// X    X  
//  XXXX X 
//         
//         
//         
//         
//         
//         
0x0030, 0x0048, 0x0030, 0x0000, 0x0078, 0x0004, 0x007C, 0x0084, 0x0084, 0x007A, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x017
//         
//  X  X   
//         
//         
//  XXXX   
// X    X  
// XXXXXX  
// X       
// X       
//  XXXX   
//         
//         
//         
//         
//         
//         
0x0000, 0x0048, 0x0000, 0x0000, 0x0078, 0x0084, 0x00FC, 0x0080, 0x0080, 0x0078, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x018
// XX      
//  X      
//   X     
//         
//  XXXX   
// X    X  
// XXXXXX  
// X       
// X       
//  XXXX   
//         
//         
//         
//         
//         
//         
0x00C0, 0x0040, 0x0020, 0x0000, 0x0078, 0x0084, 0x00FC, 0x0080, 0x0080, 0x0078, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x019
//     XX  
//     X   
//    X    
//         
//  XXXX   
// X    X  
// XXXXXX  
// X       
// X       
//  XXXX   
//         
//         
//         
//         
//         
//         
0x000C, 0x0008, 0x0010, 0x0000, 0x0078, 0x0084, 0x00FC, 0x0080, 0x0080, 0x0078, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x01A
//   X     
//  X X    
// X   X   
//         
//  XXXX   
// X    X  
// XXXXXX  
// X       
// X       
//  XXXX   
//         
//         
//         
//         
//         
//         
0x0020, 0x0050, 0x0088, 0x0000, 0x0078, 0x0084, 0x00FC, 0x0080, 0x0080, 0x0078, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x01B
//         
//  X  X   
//         
//         
//   XX    
//    X    
//    X    
//    X    
//    X    
//   XXX   
//         
//         
//         
//         
//         
//         
0x0000, 0x0048, 0x0000, 0x0000, 0x0030, 0x0010, 0x0010, 0x0010, 0x0010, 0x0038, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x01C
//         
//  X  X   
//         
//         
//  XXXX   
// X    X  
// X    X  
// X    X  
// X    X  
//  XXXX   
//         
//         
//         
//         
//         
//         
0x0000, 0x0048, 0x0000, 0x0000, 0x0078, 0x0084, 0x0084, 0x0084, 0x0084, 0x0078, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x01D
//         
//         
//         
//         
//   XX X  
//  X  X   
// X  X X  
// X X  X  
//  X  X   
// X XX    
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0034, 0x0048, 0x0094, 0x00A4, 0x0048, 0x00B0, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x01E
//         
//         
//         
//         
//  XX XX  
// X  X  X 
// X  XXXX 
// X  X    
// X  X  X 
//  XX XX  
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x006C, 0x0092, 0x009E, 0x0090, 0x0092, 0x006C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x01F
//   X     
//  X X    
// X   X   
//         
//  XXX    
// X   X   
// X   X   
// X   X   
// X   X   
//  XXX    
//         
//         
//         
//         
//         
//         
0x0020, 0x0050, 0x0088, 0x0000, 0x0070, 0x0088, 0x0088, 0x0088, 0x0088, 0x0070, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x020
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x021
//         
//    X    
//    X    
//    X    
//    X    
//    X    
//         
//         
//    X    
//    X    
//         
//         
//         
//         
//         
//         
0x0000, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0000, 0x0000, 0x0010, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x022
//         
//  X  X   
//  X  X   
//  X  X   
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0048, 0x0048, 0x0048, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x023
//         
//   X X   
//   X X   
//   X X   
// XXXXXXX 
//   X X   
// XXXXXXX 
//   X X   
//   X X   
//   X X   
//         
//         
//         
//         
//         
//         
0x0000, 0x0028, 0x0028, 0x0028, 0x00FE, 0x0028, 0x00FE, 0x0028, 0x0028, 0x0028, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x024
//         
//    X    
//  XXXXXX 
// X  X    
// X  X    
//  XXXXX  
//    X  X 
//    X  X 
// XXXXXX  
//    X    
//         
//         
//         
//         
//         
//         
0x0000, 0x0010, 0x007E, 0x0090, 0x0090, 0x007C, 0x0012, 0x0012, 0x00FC, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x025
//         
//  X      
// X X   X 
//  X   X  
//     X   
//    X    
//   X     
//  X   X  
// X   X X 
//      X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0040, 0x00A2, 0x0044, 0x0008, 0x0010, 0x0020, 0x0044, 0x008A, 0x0004, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x026
//         
//  XXX    
// X   X   
// X   X   
//  X X    
//   X     
//  X X  X 
// X   XX  
// X   XX  
//  XXX  X 
//         
//         
//         
//         
//         
//         
0x0000, 0x0070, 0x0088, 0x0088, 0x0050, 0x0020, 0x0052, 0x008C, 0x008C, 0x0072, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x027
//         
//    XX   
//    XX   
//    X    
//   X     
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0018, 0x0018, 0x0010, 0x0020, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x028
//         
//     X   
//    X    
//   X     
//   X     
//   X     
//   X     
//   X     
//    X    
//     X   
//         
//         
//         
//         
//         
//         
0x0000, 0x0008, 0x0010, 0x0020, 0x0020, 0x0020, 0x0020, 0x0020, 0x0010, 0x0008, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x029
//         
//   X     
//    X    
//     X   
//     X   
//     X   
//     X   
//     X   
//    X    
//   X     
//         
//         
//         
//         
//         
//         
0x0000, 0x0020, 0x0010, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0010, 0x0020, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x02A
//         
//         
//    X    
// X  X  X 
//  X X X  
//   XXX   
//  X X X  
// X  X  X 
//    X    
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0010, 0x0092, 0x0054, 0x0038, 0x0054, 0x0092, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x02B
//         
//         
//    X    
//    X    
//    X    
// XXXXXXX 
//    X    
//    X    
//    X    
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0010, 0x0010, 0x0010, 0x00FE, 0x0010, 0x0010, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x02C
//         
//         
//         
//         
//         
//         
//         
//         
//   XX    
//   XX    
//   X     
//  X      
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0030, 0x0030, 0x0020, 0x0040, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x02D
//         
//         
//         
//         
//         
// XXXXXXX 
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x02E
//         
//         
//         
//         
//         
//         
//         
//         
//   XX    
//   XX    
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0030, 0x0030, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x02F
//         
//         
//       X 
//      X  
//     X   
//    X    
//   X     
//  X      
// X       
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0002, 0x0004, 0x0008, 0x0010, 0x0020, 0x0040, 0x0080, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x030
//         
//   XXX   
//  X   X  
//  X   X  
//  X   X  
//  X   X  
//  X   X  
//  X   X  
//  X   X  
//   XXX   
//         
//         
//         
//         
//         
//         
0x0000, 0x0038, 0x0044, 0x0044, 0x0044, 0x0044, 0x0044, 0x0044, 0x0044, 0x0038, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x031
//         
//    X    
//   XX    
//  X X    
//    X    
//    X    
//    X    
//    X    
//    X    
//  XXXXX  
//         
//         
//         
//         
//         
//         
0x0000, 0x0010, 0x0030, 0x0050, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x007C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x032
//         
//  XXXXX  
// X     X 
//       X 
//      X  
//   XXX   
//  X      
// X       
// X       
// XXXXXXX 
//         
//         
//         
//         
//         
//         
0x0000, 0x007C, 0x0082, 0x0002, 0x0004, 0x0038, 0x0040, 0x0080, 0x0080, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x033
//         
//  XXXXX  
// X     X 
//       X 
//       X 
//   XXXX  
//       X 
//       X 
// X     X 
//  XXXXX  
//         
//         
//         
//         
//         
//         
0x0000, 0x007C, 0x0082, 0x0002, 0x0002, 0x003C, 0x0002, 0x0002, 0x0082, 0x007C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x034
//         
//      X  
//     XX  
//    X X  
//   X  X  
//  X   X  
// X    X  
// XXXXXXX 
//      X  
//      X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0004, 0x000C, 0x0014, 0x0024, 0x0044, 0x0084, 0x00FE, 0x0004, 0x0004, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x035
//         
// XXXXXXX 
// X       
// X       
// XXXXX   
//      X  
//       X 
//       X 
// X    X  
//  XXXX   
//         
//         
//         
//         
//         
//         
0x0000, 0x00FE, 0x0080, 0x0080, 0x00F8, 0x0004, 0x0002, 0x0002, 0x0084, 0x0078, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x036
//         
//   XXXX  
//  X      
// X       
// X       
// XXXXXX  
// X     X 
// X     X 
// X     X 
//  XXXXX  
//         
//         
//         
//         
//         
//         
0x0000, 0x003C, 0x0040, 0x0080, 0x0080, 0x00FC, 0x0082, 0x0082, 0x0082, 0x007C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x037
//         
// XXXXXXX 
// X     X 
//      X  
//     X   
//    X    
//   X     
//   X     
//   X     
//   X     
//         
//         
//         
//         
//         
//         
0x0000, 0x00FE, 0x0082, 0x0004, 0x0008, 0x0010, 0x0020, 0x0020, 0x0020, 0x0020, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x038
//         
//  XXXXX  
// X     X 
// X     X 
// X     X 
//  XXXXX  
// X     X 
// X     X 
// X     X 
//  XXXXX  
//         
//         
//         
//         
//         
//         
0x0000, 0x007C, 0x0082, 0x0082, 0x0082, 0x007C, 0x0082, 0x0082, 0x0082, 0x007C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x039
//         
//  XXXXX  
// X     X 
// X     X 
// X     X 
//  XXXXXX 
//       X 
//       X 
//      X  
//  XXXX   
//         
//         
//         
//         
//         
//         
0x0000, 0x007C, 0x0082, 0x0082, 0x0082, 0x007E, 0x0002, 0x0002, 0x0004, 0x0078, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x03A
//         
//         
//         
//         
//   XX    
//   XX    
//         
//         
//   XX    
//   XX    
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0030, 0x0030, 0x0000, 0x0000, 0x0030, 0x0030, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x03B
//         
//         
//         
//         
//   XX    
//   XX    
//         
//         
//   XX    
//   XX    
//   X     
//  X      
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0030, 0x0030, 0x0000, 0x0000, 0x0030, 0x0030, 0x0020, 0x0040, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x03C
//         
//     X   
//    X    
//   X     
//  X      
// X       
//  X      
//   X     
//    X    
//     X   
//         
//         
//         
//         
//         
//         
0x0000, 0x0008, 0x0010, 0x0020, 0x0040, 0x0080, 0x0040, 0x0020, 0x0010, 0x0008, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x03D
//         
//         
//         
//         
//  XXXXX  
//         
//  XXXXX  
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x007C, 0x0000, 0x007C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x03E
//         
//   X     
//    X    
//     X   
//      X  
//       X 
//      X  
//     X   
//    X    
//   X     
//         
//         
//         
//         
//         
//         
0x0000, 0x0020, 0x0010, 0x0008, 0x0004, 0x0002, 0x0004, 0x0008, 0x0010, 0x0020, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x03F
//         
//   XXXX  
//  X    X 
//  X    X 
//       X 
//     XX  
//    X    
//    X    
//         
//    X    
//         
//         
//         
//         
//         
//         
0x0000, 0x003C, 0x0042, 0x0042, 0x0002, 0x000C, 0x0010, 0x0010, 0x0000, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x040
//         
//   XXXX  
//  X    X 
// X  XX X 
// X X X X 
// X X X X 
// X XXXX  
// X       
//  X      
//   XXXX  
//         
//         
//         
//         
//         
//         
0x0000, 0x003C, 0x0042, 0x009A, 0x00AA, 0x00AA, 0x00BC, 0x0080, 0x0040, 0x003C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x041
//         
//   XXX   
//  X   X  
// X     X 
// X     X 
// X     X 
// XXXXXXX 
// X     X 
// X     X 
// X     X 
//         
//         
//         
//         
//         
//         
0x0000, 0x0038, 0x0044, 0x0082, 0x0082, 0x0082, 0x00FE, 0x0082, 0x0082, 0x0082, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x042
//         
// XXXXXX  
//  X    X 
//  X    X 
//  X    X 
//  XXXXX  
//  X    X 
//  X    X 
//  X    X 
// XXXXXX  
//         
//         
//         
//         
//         
//         
0x0000, 0x00FC, 0x0042, 0x0042, 0x0042, 0x007C, 0x0042, 0x0042, 0x0042, 0x00FC, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x043
//         
//   XXXX  
//  X    X 
// X       
// X       
// X       
// X       
// X       
//  X    X 
//   XXXX  
//         
//         
//         
//         
//         
//         
0x0000, 0x003C, 0x0042, 0x0080, 0x0080, 0x0080, 0x0080, 0x0080, 0x0042, 0x003C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x044
//         
// XXXXX   
//  X   X  
//  X    X 
//  X    X 
//  X    X 
//  X    X 
//  X    X 
//  X   X  
// XXXXX   
//         
//         
//         
//         
//         
//         
0x0000, 0x00F8, 0x0044, 0x0042, 0x0042, 0x0042, 0x0042, 0x0042, 0x0044, 0x00F8, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x045
//         
// XXXXXXX 
// X       
// X       
// X       
// XXXX    
// X       
// X       
// X       
// XXXXXXX 
//         
//         
//         
//         
//         
//         
0x0000, 0x00FE, 0x0080, 0x0080, 0x0080, 0x00F0, 0x0080, 0x0080, 0x0080, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x046
//         
// XXXXXXX 
// X       
// X       
// X       
// XXXX    
// X       
// X       
// X       
// X       
//         
//         
//         
//         
//         
//         
0x0000, 0x00FE, 0x0080, 0x0080, 0x0080, 0x00F0, 0x0080, 0x0080, 0x0080, 0x0080, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x047
//         
//   XXXX  
//  X    X 
// X       
// X       
// X       
// X  XXXX 
// X     X 
//  X    X 
//   XXXX  
//         
//         
//         
//         
//         
//         
0x0000, 0x003C, 0x0042, 0x0080, 0x0080, 0x0080, 0x009E, 0x0082, 0x0042, 0x003C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x048
//         
// X     X 
// X     X 
// X     X 
// X     X 
// XXXXXXX 
// X     X 
// X     X 
// X     X 
// X     X 
//         
//         
//         
//         
//         
//         
0x0000, 0x0082, 0x0082, 0x0082, 0x0082, 0x00FE, 0x0082, 0x0082, 0x0082, 0x0082, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x049
//         
//  XXXXX  
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//  XXXXX  
//         
//         
//         
//         
//         
//         
0x0000, 0x007C, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x007C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x04A
//         
//      X  
//      X  
//      X  
//      X  
//      X  
//      X  
//      X  
//  X   X  
//   XXX   
//         
//         
//         
//         
//         
//         
0x0000, 0x0004, 0x0004, 0x0004, 0x0004, 0x0004, 0x0004, 0x0004, 0x0044, 0x0038, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x04B
//         
// X     X 
// X    X  
// X   X   
// X  X    
// X X     
// XX X    
// X   X   
// X    X  
// X     X 
//         
//         
//         
//         
//         
//         
0x0000, 0x0082, 0x0084, 0x0088, 0x0090, 0x00A0, 0x00D0, 0x0088, 0x0084, 0x0082, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x04C
//         
// X       
// X       
// X       
// X       
// X       
// X       
// X       
// X       
// XXXXXXX 
//         
//         
//         
//         
//         
//         
0x0000, 0x0080, 0x0080, 0x0080, 0x0080, 0x0080, 0x0080, 0x0080, 0x0080, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x04D
//         
// X     X 
// XX   XX 
// X X X X 
// X  X  X 
// X  X  X 
// X     X 
// X     X 
// X     X 
// X     X 
//         
//         
//         
//         
//         
//         
0x0000, 0x0082, 0x00C6, 0x00AA, 0x0092, 0x0092, 0x0082, 0x0082, 0x0082, 0x0082, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x04E
//         
// X     X 
// XX    X 
// X X   X 
// X  X  X 
// X   X X 
// X    XX 
// X     X 
// X     X 
// X     X 
//         
//         
//         
//         
//         
//         
0x0000, 0x0082, 0x00C2, 0x00A2, 0x0092, 0x008A, 0x0086, 0x0082, 0x0082, 0x0082, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x04F
//         
//   XXX   
//  X   X  
// X     X 
// X     X 
// X     X 
// X     X 
// X     X 
//  X   X  
//   XXX   
//         
//         
//         
//         
//         
//         
0x0000, 0x0038, 0x0044, 0x0082, 0x0082, 0x0082, 0x0082, 0x0082, 0x0044, 0x0038, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x050
//         
// XXXXXX  
// X     X 
// X     X 
// X     X 
// XXXXXX  
// X       
// X       
// X       
// X       
//         
//         
//         
//         
//         
//         
0x0000, 0x00FC, 0x0082, 0x0082, 0x0082, 0x00FC, 0x0080, 0x0080, 0x0080, 0x0080, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x051
//         
//   XXX   
//  X   X  
// X     X 
// X     X 
// X     X 
// X  X  X 
// X   X X 
//  X   X  
//   XXX X 
//         
//         
//         
//         
//         
//         
0x0000, 0x0038, 0x0044, 0x0082, 0x0082, 0x0082, 0x0092, 0x008A, 0x0044, 0x003A, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x052
//         
// XXXXXX  
// X     X 
// X     X 
// X     X 
// XXXXXX  
// X  X    
// X   X   
// X    X  
// X     X 
//         
//         
//         
//         
//         
//         
0x0000, 0x00FC, 0x0082, 0x0082, 0x0082, 0x00FC, 0x0090, 0x0088, 0x0084, 0x0082, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x053
//         
//  XXXXX  
// X     X 
// X       
// X       
//  XXXXX  
//       X 
//       X 
// X     X 
//  XXXXX  
//         
//         
//         
//         
//         
//         
0x0000, 0x007C, 0x0082, 0x0080, 0x0080, 0x007C, 0x0002, 0x0002, 0x0082, 0x007C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x054
//         
// XXXXXXX 
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//         
//         
//         
//         
//         
//         
0x0000, 0x00FE, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x055
//         
// X     X 
// X     X 
// X     X 
// X     X 
// X     X 
// X     X 
// X     X 
// X     X 
//  XXXXX  
//         
//         
//         
//         
//         
//         
0x0000, 0x0082, 0x0082, 0x0082, 0x0082, 0x0082, 0x0082, 0x0082, 0x0082, 0x007C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x056
//         
// X     X 
// X     X 
// X     X 
//  X   X  
//  X   X  
//   X X   
//   X X   
//    X    
//    X    
//         
//         
//         
//         
//         
//         
0x0000, 0x0082, 0x0082, 0x0082, 0x0044, 0x0044, 0x0028, 0x0028, 0x0010, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x057
//         
// X     X 
// X     X 
// X     X 
// X     X 
// X  X  X 
// X  X  X 
// X X X X 
// XX   XX 
// X     X 
//         
//         
//         
//         
//         
//         
0x0000, 0x0082, 0x0082, 0x0082, 0x0082, 0x0092, 0x0092, 0x00AA, 0x00C6, 0x0082, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x058
//         
// X     X 
// X     X 
//  X   X  
//   X X   
//    X    
//   X X   
//  X   X  
// X     X 
// X     X 
//         
//         
//         
//         
//         
//         
0x0000, 0x0082, 0x0082, 0x0044, 0x0028, 0x0010, 0x0028, 0x0044, 0x0082, 0x0082, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x059
//         
// X     X 
// X     X 
//  X   X  
//   X X   
//    X    
//    X    
//    X    
//    X    
//    X    
//         
//         
//         
//         
//         
//         
0x0000, 0x0082, 0x0082, 0x0044, 0x0028, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x05A
//         
// XXXXXXX 
//       X 
//      X  
//     X   
//    X    
//   X     
//  X      
// X       
// XXXXXXX 
//         
//         
//         
//         
//         
//         
0x0000, 0x00FE, 0x0002, 0x0004, 0x0008, 0x0010, 0x0020, 0x0040, 0x0080, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x05B
//         
//   XXXX  
//   X     
//   X     
//   X     
//   X     
//   X     
//   X     
//   X     
//   XXXX  
//         
//         
//         
//         
//         
//         
0x0000, 0x003C, 0x0020, 0x0020, 0x0020, 0x0020, 0x0020, 0x0020, 0x0020, 0x003C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x05C
//         
//         
// X       
//  X      
//   X     
//    X    
//     X   
//      X  
//       X 
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0080, 0x0040, 0x0020, 0x0010, 0x0008, 0x0004, 0x0002, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x05D
//         
//  XXXX   
//     X   
//     X   
//     X   
//     X   
//     X   
//     X   
//     X   
//  XXXX   
//         
//         
//         
//         
//         
//         
0x0000, 0x0078, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0078, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x05E
//         
//    X    
//   X X   
//  X   X  
// X     X 
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0010, 0x0028, 0x0044, 0x0082, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x05F
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
// XXXXXXXX
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x00FF, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x060
//         
//   XX    
//   XX    
//    X    
//     X   
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0030, 0x0030, 0x0010, 0x0008, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x061
//         
//         
//         
//         
//  XXXX   
//      X  
//  XXXXX  
// X    X  
// X    X  
//  XXXX X 
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0078, 0x0004, 0x007C, 0x0084, 0x0084, 0x007A, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x062
//         
// X       
// X       
// X       
// X XXX   
// XX   X  
// X    X  
// X    X  
// XX   X  
// X XXX   
//         
//         
//         
//         
//         
//         
0x0000, 0x0080, 0x0080, 0x0080, 0x00B8, 0x00C4, 0x0084, 0x0084, 0x00C4, 0x00B8, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x063
//         
//         
//         
//         
//  XXXX   
// X    X  
// X       
// X       
// X    X  
//  XXXX   
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0078, 0x0084, 0x0080, 0x0080, 0x0084, 0x0078, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x064
//         
//      X  
//      X  
//      X  
//  XXX X  
// X   XX  
// X    X  
// X    X  
// X   XX  
//  XXX X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0004, 0x0004, 0x0004, 0x0074, 0x008C, 0x0084, 0x0084, 0x008C, 0x0074, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x065
//         
//         
//         
//         
//  XXXX   
// X    X  
// XXXXXX  
// X       
// X       
//  XXXX   
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0078, 0x0084, 0x00FC, 0x0080, 0x0080, 0x0078, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x066
//         
//    XX   
//   X  X  
//   X     
//   X     
// XXXXX   
//   X     
//   X     
//   X     
//   X     
//         
//         
//         
//         
//         
//         
0x0000, 0x0018, 0x0024, 0x0020, 0x0020, 0x00F8, 0x0020, 0x0020, 0x0020, 0x0020, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x067
//         
//         
//         
//         
//  XXX X  
// X   XX  
// X    X  
// X    X  
// X   XX  
//  XXX X  
//      X  
// X    X  
//  XXXX   
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0074, 0x008C, 0x0084, 0x0084, 0x008C, 0x0074, 0x0004, 0x0084, 0x0078, 0x0000, 0x0000, 0x0000, 
// Character 0x068
//         
// X       
// X       
// X       
// X XXX   
// XX   X  
// X    X  
// X    X  
// X    X  
// X    X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0080, 0x0080, 0x0080, 0x00B8, 0x00C4, 0x0084, 0x0084, 0x0084, 0x0084, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x069
//         
//         
//    X    
//         
//   XX    
//    X    
//    X    
//    X    
//    X    
//   XXX   
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0010, 0x0000, 0x0030, 0x0010, 0x0010, 0x0010, 0x0010, 0x0038, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x06A
//         
//         
//     X   
//         
//    XX   
//     X   
//     X   
//     X   
//     X   
//     X   
//     X   
//  X  X   
//   XX    
//         
//         
//         
0x0000, 0x0000, 0x0008, 0x0000, 0x0018, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0048, 0x0030, 0x0000, 0x0000, 0x0000, 
// Character 0x06B
//         
// X       
// X       
// X       
// X   X   
// X  X    
// X X     
// XX X    
// X   X   
// X    X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0080, 0x0080, 0x0080, 0x0088, 0x0090, 0x00A0, 0x00D0, 0x0088, 0x0084, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x06C
//         
//   XX    
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//   XXX   
//         
//         
//         
//         
//         
//         
0x0000, 0x0030, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0038, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x06D
//         
//         
//         
//         
// XXX XX  
// X  X  X 
// X  X  X 
// X  X  X 
// X  X  X 
// X  X  X 
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x00EC, 0x0092, 0x0092, 0x0092, 0x0092, 0x0092, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x06E
//         
//         
//         
//         
// X XXX   
// XX   X  
// X    X  
// X    X  
// X    X  
// X    X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x00B8, 0x00C4, 0x0084, 0x0084, 0x0084, 0x0084, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x06F
//         
//         
//         
//         
//  XXXX   
// X    X  
// X    X  
// X    X  
// X    X  
//  XXXX   
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0078, 0x0084, 0x0084, 0x0084, 0x0084, 0x0078, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x070
//         
//         
//         
//         
// X XXX   
// XX   X  
// X    X  
// X    X  
// XX   X  
// X XXX   
// X       
// X       
// X       
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x00B8, 0x00C4, 0x0084, 0x0084, 0x00C4, 0x00B8, 0x0080, 0x0080, 0x0080, 0x0000, 0x0000, 0x0000, 
// Character 0x071
//         
//         
//         
//         
//  XXX X  
// X   XX  
// X    X  
// X    X  
// X   XX  
//  XXX X  
//      X  
//     XXX 
//      X  
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0074, 0x008C, 0x0084, 0x0084, 0x008C, 0x0074, 0x0004, 0x000E, 0x0004, 0x0000, 0x0000, 0x0000, 
// Character 0x072
//         
//         
//         
//         
// X XXX   
// XX   X  
// X       
// X       
// X       
// X       
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x00B8, 0x00C4, 0x0080, 0x0080, 0x0080, 0x0080, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x073
//         
//         
//         
//         
//  XXXX   
// X    X  
//  XX     
//    XX   
// X    X  
//  XXXX   
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0078, 0x0084, 0x0060, 0x0018, 0x0084, 0x0078, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x074
//         
//         
//   X     
//   X     
// XXXXX   
//   X     
//   X     
//   X     
//   X  X  
//    XX   
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0020, 0x0020, 0x00F8, 0x0020, 0x0020, 0x0020, 0x0024, 0x0018, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x075
//         
//         
//         
//         
// X    X  
// X    X  
// X    X  
// X    X  
// X   XX  
//  XXX X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0084, 0x0084, 0x0084, 0x0084, 0x008C, 0x0074, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x076
//         
//         
//         
//         
// X     X 
// X     X 
// X     X 
//  X   X  
//   X X   
//    X    
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0082, 0x0082, 0x0082, 0x0044, 0x0028, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x077
//         
//         
//         
//         
// X     X 
// X  X  X 
// X  X  X 
// X  X  X 
// X  X  X 
//  XX XX  
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0082, 0x0092, 0x0092, 0x0092, 0x0092, 0x006C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x078
//         
//         
//         
//         
// X    X  
//  X  X   
//   XX    
//   XX    
//  X  X   
// X    X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0084, 0x0048, 0x0030, 0x0030, 0x0048, 0x0084, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x079
//         
//         
//         
//         
// X    X  
// X    X  
// X    X  
// X    X  
// X   XX  
//  XXX X  
//      X  
// X    X  
//  XXXX   
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0084, 0x0084, 0x0084, 0x0084, 0x008C, 0x0074, 0x0004, 0x0084, 0x0078, 0x0000, 0x0000, 0x0000, 
// Character 0x07A
//         
//         
//         
//         
// XXXXXX  
//     X   
//    X    
//   X     
//  X      
// XXXXXX  
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x00FC, 0x0008, 0x0010, 0x0020, 0x0040, 0x00FC, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x07B
//         
//    XXX  
//   X     
//   X     
//   X     
//  X      
//   X     
//   X     
//   X     
//    XXX  
//         
//         
//         
//         
//         
//         
0x0000, 0x001C, 0x0020, 0x0020, 0x0020, 0x0040, 0x0020, 0x0020, 0x0020, 0x001C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x07C
//         
//    X    
//    X    
//    X    
//         
//    X    
//    X    
//    X    
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0010, 0x0010, 0x0010, 0x0000, 0x0010, 0x0010, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x07D
//         
//  XXX    
//     X   
//     X   
//     X   
//      X  
//     X   
//     X   
//     X   
//  XXX    
//         
//         
//         
//         
//         
//         
0x0000, 0x0070, 0x0008, 0x0008, 0x0008, 0x0004, 0x0008, 0x0008, 0x0008, 0x0070, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x07E
//         
//         
//  XXX  X 
// X   XX  
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0072, 0x008C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x07F
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x080
//         
//    XXX  
//   X   X 
//   X   X 
//   X   X 
//    XXX  
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x001C, 0x0022, 0x0022, 0x0022, 0x001C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x081
//         
//     X   
//    XX   
//     X   
//     X   
//   XXXXX 
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0008, 0x0018, 0x0008, 0x0008, 0x003E, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x082
//         
//    XXX  
//   X   X 
//      X  
//     X   
//   XXXXX 
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x001C, 0x0022, 0x0004, 0x0008, 0x003E, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x083
//         
//   XXXXX 
//      X  
//     XX  
//   X   X 
//    XXX  
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x003E, 0x0004, 0x000C, 0x0022, 0x001C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x084
//         
//      X  
//     XX  
//    X X  
//   XXXX  
//      X  
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0004, 0x000C, 0x0014, 0x003C, 0x0004, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x085
//         
//   XXXX  
//   X     
//   XXXX  
//       X 
//   XXXX  
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x003C, 0x0020, 0x003C, 0x0002, 0x003C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x086
//         
//    XXX  
//   X     
//   XXXX  
//   X   X 
//    XXX  
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x001C, 0x0020, 0x003C, 0x0022, 0x001C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x087
//         
//   XXXXX 
//       X 
//      X  
//     X   
//     X   
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x003E, 0x0002, 0x0004, 0x0008, 0x0008, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x088
//         
//    XXX  
//   X   X 
//    XXX  
//   X   X 
//    XXX  
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x001C, 0x0022, 0x001C, 0x0022, 0x001C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x089
//         
//    XXX  
//   X   X 
//    XXXX 
//       X 
//    XXX  
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x001C, 0x0022, 0x001E, 0x0002, 0x001C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x08A
//         
//         
//         
//   XXXXX 
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x003E, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x08B
//         
//     X   
//     X   
//   XXXXX 
//     X   
//     X   
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0008, 0x0008, 0x003E, 0x0008, 0x0008, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x08C
//         
//    XXX  
//   X   X 
//   XXXXX 
//   X   X 
//   X   X 
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x001C, 0x0022, 0x003E, 0x0022, 0x0022, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x08D
//         
//   XXXX  
//    X  X 
//    XXX  
//    X  X 
//   XXXX  
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x003C, 0x0012, 0x001C, 0x0012, 0x003C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x08E
//         
//    XXX  
//   X   X 
//   X     
//   X   X 
//    XXX  
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x001C, 0x0022, 0x0020, 0x0022, 0x001C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x08F
//         
//     X   
//   X X X 
//    XXX  
//   X X X 
//     X   
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0008, 0x002A, 0x001C, 0x002A, 0x0008, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x090
//         
//         
//         
//         
//         
//         
//         
//    XXX  
//   X   X 
//   X   X 
//   X   X 
//    XXX  
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x001C, 0x0022, 0x0022, 0x0022, 0x001C, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x091
//         
//         
//         
//         
//         
//         
//         
//     X   
//    XX   
//     X   
//     X   
//   XXXXX 
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0008, 0x0018, 0x0008, 0x0008, 0x003E, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x092
//         
//         
//         
//         
//         
//         
//         
//    XXX  
//   X   X 
//      X  
//     X   
//   XXXXX 
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x001C, 0x0022, 0x0004, 0x0008, 0x003E, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x093
//         
//         
//         
//         
//         
//         
//         
//   XXXXX 
//      X  
//     XX  
//   X   X 
//    XXX  
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x003E, 0x0004, 0x000C, 0x0022, 0x001C, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x094
//         
//         
//         
//         
//         
//         
//         
//      X  
//     XX  
//    X X  
//   XXXXX 
//      X  
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0004, 0x000C, 0x0014, 0x003E, 0x0004, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x095
//         
//         
//         
//         
//         
//         
//         
//   XXXX  
//   X     
//   XXXX  
//       X 
//   XXXX  
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x003C, 0x0020, 0x003C, 0x0002, 0x003C, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x096
//         
//         
//         
//         
//         
//         
//         
//    XXX  
//   X     
//   XXXX  
//   X   X 
//   XXXX  
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x001C, 0x0020, 0x003C, 0x0022, 0x003C, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x097
//         
//         
//         
//         
//         
//         
//         
//   XXXXX 
//       X 
//      X  
//     X   
//     X   
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x003E, 0x0002, 0x0004, 0x0008, 0x0008, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x098
//         
//         
//         
//         
//         
//         
//         
//    XXX  
//   X   X 
//    XXX  
//   X   X 
//    XXX  
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x001C, 0x0022, 0x001C, 0x0022, 0x001C, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x099
//         
//         
//         
//         
//         
//         
//         
//    XXX  
//   X   X 
//    XXXX 
//       X 
//    XXX  
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x001C, 0x0022, 0x001E, 0x0002, 0x001C, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x09A
//         
//         
//         
//         
//         
//         
//         
//         
//         
//   XXXXX 
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x003E, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x09B
//         
//         
//         
//         
//         
//         
//         
//     X   
//     X   
//   XXXXX 
//     X   
//     X   
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0008, 0x0008, 0x003E, 0x0008, 0x0008, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x09C
//         
//         
//         
//         
//         
//         
//         
//    XXX  
//   X   X 
//   XXXXX 
//   X   X 
//   X   X 
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x001C, 0x0022, 0x003E, 0x0022, 0x0022, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x09D
//         
//         
//         
//         
//         
//         
//         
//   XXXX  
//    X  X 
//    XXX  
//    X  X 
//   XXXX  
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x003C, 0x0012, 0x001C, 0x0012, 0x003C, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x09E
//         
//         
//         
//         
//         
//         
//         
//    XXX  
//   X   X 
//   X     
//   X   X 
//    XXX  
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x001C, 0x0022, 0x0020, 0x0022, 0x001C, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x09F
//         
//         
//         
//         
//         
//         
//         
//     X   
//   X X X 
//    XXX  
//   X X X 
//     X   
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0008, 0x002A, 0x001C, 0x002A, 0x0008, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0A0
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0A1
//         
//         
//         
//         
//  XX  XX 
// X  XX   
// X  X    
// X  X    
// X  XX   
//  XX  XX 
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0066, 0x0098, 0x0090, 0x0090, 0x0098, 0x0066, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0A2
//         
//         
//  XXXX   
// X    X  
// X    X  
// X  XX   
// X    X  
// X    X  
// X    X  
// X XXX   
// X       
// X       
// X       
//         
//         
//         
0x0000, 0x0000, 0x0078, 0x0084, 0x0084, 0x0098, 0x0084, 0x0084, 0x0084, 0x00B8, 0x0080, 0x0080, 0x0080, 0x0000, 0x0000, 0x0000, 
// Character 0x0A3
//         
//         
//         
//         
//  X   XX 
// X X X   
// X  X    
//    X    
//    X    
//    X    
//    X    
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0046, 0x00A8, 0x0090, 0x0010, 0x0010, 0x0010, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0A4
//         
//         
//  XXXXX  
// X       
//  X      
//  XXXX   
// X    X  
// X    X  
// X    X  
//  XXXX   
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x007C, 0x0080, 0x0040, 0x0078, 0x0084, 0x0084, 0x0084, 0x0078, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0A5
//         
//         
//         
//  XXXX   
// X    X  
// X       
//  XXX    
// X       
// X    X  
//  XXXX   
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0078, 0x0084, 0x0080, 0x0070, 0x0080, 0x0084, 0x0078, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0A6
//         
//         
//  X      
//  X      
//   XXXX  
//  X      
// X       
// X       
// X       
//  XXXX   
//      X  
//  XXXX   
//         
//         
//         
//         
0x0000, 0x0000, 0x0040, 0x0040, 0x003C, 0x0040, 0x0080, 0x0080, 0x0080, 0x0078, 0x0004, 0x0078, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0A7
//         
//         
//         
//         
// XX XX   
// X X  X  
//   X  X  
//   X  X  
//   X  X  
//   X  X  
//      X  
//       X 
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x00D8, 0x00A4, 0x0024, 0x0024, 0x0024, 0x0024, 0x0004, 0x0002, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0A8
//         
//         
//         
//   XXX   
//  X   X  
//  X   X  
//  XXXXX  
//  X   X  
//  X   X  
//   XXX   
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0038, 0x0044, 0x0044, 0x007C, 0x0044, 0x0044, 0x0038, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0A9
//         
//         
//         
//         
//  X      
//  X      
//  X      
//  X      
//  X  X   
//   XX    
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0040, 0x0040, 0x0040, 0x0040, 0x0048, 0x0030, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0AA
//         
//         
//         
//         
//  XX   X 
// X X  X  
//   X X   
//   XX    
//   X X X 
//  XX  X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0062, 0x00A4, 0x0028, 0x0030, 0x002A, 0x0064, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0AB
//         
//         
//         
// X       
// XX      
// X X     
//    X    
//   X X   
//  X   X  
// X     X 
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0080, 0x00C0, 0x00A0, 0x0010, 0x0028, 0x0044, 0x0082, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0AC
//         
//         
//         
//         
//  X    X 
//  X    X 
//  X    X 
//  X    X 
//  X    X 
//  XXXXX  
//  X      
//  X      
// X       
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0042, 0x0042, 0x0042, 0x0042, 0x0042, 0x007C, 0x0040, 0x0040, 0x0080, 0x0000, 0x0000, 0x0000, 
// Character 0x0AD
//         
//         
//         
//         
// X     X 
//  X    X 
//  X   X  
//  X XX   
//  XX     
//  X      
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0082, 0x0042, 0x0044, 0x0058, 0x0060, 0x0040, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0AE
//         
//         
//         
//  X      
//   XXXX  
//  X      
//   XXXX  
//  X      
// X       
//  XXXXX  
//       X 
//  XXXXX  
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0040, 0x003C, 0x0040, 0x003C, 0x0040, 0x0080, 0x007C, 0x0002, 0x007C, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0AF
//         
//         
//         
//         
// XXXXXXX 
//   X  X  
//   X  X  
//   X  X  
//  X   X  
// X    X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x00FE, 0x0024, 0x0024, 0x0024, 0x0044, 0x0084, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0B0
//         
//         
//         
//         
//         
//   XXX   
//  X   X  
//  X   X  
//  X   X  
//   XXX   
//   X     
//    X    
//  XX     
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0038, 0x0044, 0x0044, 0x0044, 0x0038, 0x0020, 0x0010, 0x0060, 0x0000, 0x0000, 0x0000, 
// Character 0x0B1
//         
//         
//         
//         
//       X 
//   XXXX  
//  X   X  
//  X   X  
//  X   X  
//   XXX   
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0002, 0x003C, 0x0044, 0x0044, 0x0044, 0x0038, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0B2
//         
//         
//         
//         
//       X 
//  XXXXX  
// X  X    
//    X    
//    X    
//     X   
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0002, 0x007C, 0x0090, 0x0010, 0x0010, 0x0008, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0B3
//         
//         
//         
//         
//         
//  X   X  
// X X  X  
//   X  X  
//   X  X  
//    XX   
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0044, 0x00A4, 0x0024, 0x0024, 0x0018, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0B4
//         
//         
//         
//         
//         
//  X  XX  
// X  X  X 
// X  X  X 
// X  X X  
//  XXXX   
//    X    
//    X    
//    X    
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x004C, 0x0092, 0x0092, 0x0094, 0x0078, 0x0010, 0x0010, 0x0010, 0x0000, 0x0000, 0x0000, 
// Character 0x0B5
//         
//         
//         
//         
// XX   X  
//   X X   
//    X    
//   XX    
//  X  X   
// X    XX 
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x00C4, 0x0028, 0x0010, 0x0030, 0x0048, 0x0086, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0B6
//         
//         
//         
//         
//    X    
// X  X  X 
//  X X X  
//  X X X  
//  X X X  
//   XXX   
//    X    
//    X    
//    X    
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0010, 0x0092, 0x0054, 0x0054, 0x0054, 0x0038, 0x0010, 0x0010, 0x0010, 0x0000, 0x0000, 0x0000, 
// Character 0x0B7
//         
//         
//         
//         
//         
//  X   X  
// X     X 
// X  X  X 
// X  X  X 
//  XX XX  
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0044, 0x0082, 0x0092, 0x0092, 0x006C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0B8
//         
//         
//         
//         
//         
//         
//         
//         
//         
//    X    
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0B9
//         
//   XXX   
//  X   X  
// X     X 
// X     X 
// X XXX X 
// X     X 
// X     X 
//  X   X  
//   XXX   
//         
//         
//         
//         
//         
//         
0x0000, 0x0038, 0x0044, 0x0082, 0x0082, 0x00BA, 0x0082, 0x0082, 0x0044, 0x0038, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0BA
//         
//   XXX   
//  X   X  
// X     X 
// X     X 
// X     X 
//  X   X  
//  X   X  
//   X X   
// XXX XXX 
//         
//         
//         
//         
//         
//         
0x0000, 0x0038, 0x0044, 0x0082, 0x0082, 0x0082, 0x0044, 0x0044, 0x0028, 0x00EE, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0BB
//         
// X  X  X 
// X  X  X 
// X  X  X 
// X  X  X 
// X  X  X 
//  XXXXX  
//    X    
//    X    
//    X    
//         
//         
//         
//         
//         
//         
0x0000, 0x0092, 0x0092, 0x0092, 0x0092, 0x0092, 0x007C, 0x0010, 0x0010, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0BC
//         
// X     X 
//  X   X  
//   X X   
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//         
//         
//         
//         
//         
//         
0x0000, 0x0082, 0x0044, 0x0028, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0BD
//         
// XXXXXXX 
// X     X 
// X     X 
// X     X 
// X     X 
// X     X 
// X     X 
// X     X 
// X     X 
//         
//         
//         
//         
//         
//         
0x0000, 0x00FE, 0x0082, 0x0082, 0x0082, 0x0082, 0x0082, 0x0082, 0x0082, 0x0082, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0BE
//         
// XXXXXXX 
//  X      
//   X     
//    X    
//     X   
//    X    
//   X     
//  X      
// XXXXXXX 
//         
//         
//         
//         
//         
//         
0x0000, 0x00FE, 0x0040, 0x0020, 0x0010, 0x0008, 0x0010, 0x0020, 0x0040, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0BF
//         
//         
//       X 
//      XX 
//     X X 
//    X  X 
//   X   X 
//  X    X 
// X     X 
// XXXXXXX 
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0002, 0x0006, 0x000A, 0x0012, 0x0022, 0x0042, 0x0082, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0C0
//         
//    X    
//    X    
//  XXXXX  
// X  X  X 
// X  X  X 
// X  X  X 
// X  X  X 
//  XXXXX  
//    X    
//    X    
//         
//         
//         
//         
//         
0x0000, 0x0010, 0x0010, 0x007C, 0x0092, 0x0092, 0x0092, 0x0092, 0x007C, 0x0010, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0C1
//         
// XXXXXXX 
// X       
// X       
// X       
// X       
// X       
// X       
// X       
// X       
//         
//         
//         
//         
//         
//         
0x0000, 0x00FE, 0x0080, 0x0080, 0x0080, 0x0080, 0x0080, 0x0080, 0x0080, 0x0080, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0C2
//         
//         
//    X    
//    X    
//   X X   
//   X X   
//  X   X  
//  X   X  
// X     X 
// X     X 
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0010, 0x0010, 0x0028, 0x0028, 0x0044, 0x0044, 0x0082, 0x0082, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0C3
//         
// XX   XX 
//  X   X  
//   X X   
//    X    
//    X    
//    X    
//   X X   
//  X   X  
// XX   XX 
//         
//         
//         
//         
//         
//         
0x0000, 0x00C6, 0x0044, 0x0028, 0x0010, 0x0010, 0x0010, 0x0028, 0x0044, 0x00C6, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0C4
//         
// XXXXXXX 
//         
//         
//         
//  XXXXX  
//         
//         
//         
// XXXXXXX 
//         
//         
//         
//         
//         
//         
0x0000, 0x00FE, 0x0000, 0x0000, 0x0000, 0x007C, 0x0000, 0x0000, 0x0000, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0C5
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
// XXXXXXXX
// XXXXXXXX
// XXXXXXXX
// XXXXXXXX
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x00FF, 0x00FF, 0x00FF, 0x00FF, 0x0000, 0x0000, 
// Character 0x0C6
//         
//         
//         
//         
//         
//         
//         
// XXXXXXXX
// XXXXXXXX
// XXXXXXXX
// XXXXXXXX
// XXXXXXXX
// XXXXXXXX
// XXXXXXXX
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x00FF, 0x00FF, 0x00FF, 0x00FF, 0x00FF, 0x00FF, 0x00FF, 0x0000, 0x0000, 
// Character 0x0C7
//         
//         
//         
//         
// XXXXXXXX
// XXXXXXXX
// XXXXXXXX
// XXXXXXXX
// XXXXXXXX
// XXXXXXXX
// XXXXXXXX
// XXXXXXXX
// XXXXXXXX
// XXXXXXXX
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x00FF, 0x00FF, 0x00FF, 0x00FF, 0x00FF, 0x00FF, 0x00FF, 0x00FF, 0x00FF, 0x00FF, 0x0000, 0x0000, 
// Character 0x0C8
// XXXXXXXX
// XXXXXXXX
// XXXXXXXX
// XXXXXXXX
// XXXXXXXX
// XXXXXXXX
// XXXXXXXX
// XXXXXXXX
// XXXXXXXX
// XXXXXXXX
// XXXXXXXX
// XXXXXXXX
// XXXXXXXX
// XXXXXXXX
//         
//         
0x00FF, 0x00FF, 0x00FF, 0x00FF, 0x00FF, 0x00FF, 0x00FF, 0x00FF, 0x00FF, 0x00FF, 0x00FF, 0x00FF, 0x00FF, 0x00FF, 0x0000, 0x0000, 
// Character 0x0C9
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
// XXXXXXXX
//         
// XXXXXXXX
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x00FF, 0x0000, 0x00FF, 0x0000, 0x0000, 
// Character 0x0CA
//         
//         
//         
//         
//         
//         
//         
// XXXXXXXX
//         
// XXXXXXXX
//         
// XXXXXXXX
//         
// XXXXXXXX
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x00FF, 0x0000, 0x00FF, 0x0000, 0x00FF, 0x0000, 0x00FF, 0x0000, 0x0000, 
// Character 0x0CB
//         
//         
//         
//         
//         
// XXXXXXXX
//         
// XXXXXXXX
//         
// XXXXXXXX
//         
// XXXXXXXX
//         
// XXXXXXXX
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x00FF, 0x0000, 0x00FF, 0x0000, 0x00FF, 0x0000, 0x00FF, 0x0000, 0x00FF, 0x0000, 0x0000, 
// Character 0x0CC
//         
// XXXXXXXX
//         
// XXXXXXXX
//         
// XXXXXXXX
//         
// XXXXXXXX
//         
// XXXXXXXX
//         
// XXXXXXXX
//         
// XXXXXXXX
//         
//         
0x0000, 0x00FF, 0x0000, 0x00FF, 0x0000, 0x00FF, 0x0000, 0x00FF, 0x0000, 0x00FF, 0x0000, 0x00FF, 0x0000, 0x00FF, 0x0000, 0x0000, 
// Character 0x0CD
//         
//         
//         
//         
//   XX    
//   XX    
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0030, 0x0030, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0CE
//         
//         
//         
//    X    
//         
// XXXXXXX 
//         
//    X    
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0010, 0x0000, 0x00FE, 0x0000, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0CF
//         
//         
//         
//         
//  XX   X 
// X  X  X 
// X   XX  
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0062, 0x0092, 0x008C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0D0
//         
//         
//         
//   XXXXX 
//  X      
// X       
// X       
//  X      
//   XXXXX 
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x003E, 0x0040, 0x0080, 0x0080, 0x0040, 0x003E, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0D1
//         
//         
//         
// XXXXX   
//      X  
//       X 
//       X 
//      X  
// XXXXX   
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x00F8, 0x0004, 0x0002, 0x0002, 0x0004, 0x00F8, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0D2
//     XX  
//    X  X 
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
// X  X    
//  XX     
//         
//         
0x000C, 0x0012, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0090, 0x0060, 0x0000, 0x0000, 
// Character 0x0D3
//    XXXXX
//    X    
//    X    
//    X    
// XX X    
//  X X    
//  X X    
//  X X    
//  XX     
//  X      
//  X      
//         
//         
//         
//         
//         
0x001F, 0x0010, 0x0010, 0x0010, 0x00D0, 0x0050, 0x0050, 0x0050, 0x0060, 0x0040, 0x0040, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0D4
//         
//         
//   XXX   
//  X   X  
// X     X 
// X     X 
// X     X 
// X     X 
// X     X 
// X     X 
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0038, 0x0044, 0x0082, 0x0082, 0x0082, 0x0082, 0x0082, 0x0082, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0D5
//         
//         
// X     X 
// X     X 
// X     X 
// X     X 
// X     X 
// X     X 
//  X   X  
//   XXX   
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0082, 0x0082, 0x0082, 0x0082, 0x0082, 0x0082, 0x0044, 0x0038, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0D6
//         
//         
//    X    
//    X    
//  XXXXX  
//    X    
//    X    
//         
//  XXXXX  
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0010, 0x0010, 0x007C, 0x0010, 0x0010, 0x0000, 0x007C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0D7
//         
//         
//         
//  XX     
// X  X  X 
//     XX  
//  XX     
// X  X  X 
//     XX  
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0060, 0x0092, 0x000C, 0x0060, 0x0092, 0x000C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0D8
//         
//         
//         
//  XX XX  
// X  X  X 
// X  X  X 
//  XX XX  
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x006C, 0x0092, 0x0092, 0x006C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0D9
//         
//         
//   XXX   
//  X      
// X       
// XXXX    
// X       
//  X      
//   XXX   
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0038, 0x0040, 0x0080, 0x00F0, 0x0080, 0x0040, 0x0038, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0DA
//         
//         
//         
//         
// XXXXXXX 
//       X 
//       X 
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x00FE, 0x0002, 0x0002, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0DB
//         
//      X  
//     X   
//    X    
//   X     
//  X      
// XXXXXX  
//         
// XXXXXX  
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0004, 0x0008, 0x0010, 0x0020, 0x0040, 0x00FC, 0x0000, 0x00FC, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0DC
//         
// X       
//  X      
//   X     
//    X    
//     X   
// XXXXXX  
//         
// XXXXXX  
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0080, 0x0040, 0x0020, 0x0010, 0x0008, 0x00FC, 0x0000, 0x00FC, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0DD
//         
//         
//      X  
//     X   
// XXXXXXX 
//    X    
// XXXXXXX 
//   X     
//  X      
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0004, 0x0008, 0x00FE, 0x0010, 0x00FE, 0x0020, 0x0040, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0DE
//         
//         
//       X 
//      X  
//     X   
//    X    
//   X     
//  X      
// X       
// XXXXXXX 
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0002, 0x0004, 0x0008, 0x0010, 0x0020, 0x0040, 0x0080, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0DF
//         
//  X  X   
//  X  X   
//  X  X   
//  X  X   
//  X  X   
//  X  X   
//  X  X   
//  X  X   
//  X  X   
//         
//         
//         
//         
//         
//         
0x0000, 0x0048, 0x0048, 0x0048, 0x0048, 0x0048, 0x0048, 0x0048, 0x0048, 0x0048, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0E0
//         
//         
//         
//         
//         
//         
//         
// XXXXXXXX
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x00FF, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0E1
//     X   
//     X   
//     X   
//     X   
//     X   
//     X   
//     X   
//     XXXX
//         
//         
//         
//         
//         
//         
//         
//         
0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x000F, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0E2
//     X   
//     X   
//     X   
//     X   
//     X   
//     X   
//     X   
// XXXXXXXX
//         
//         
//         
//         
//         
//         
//         
//         
0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x00FF, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0E3
//     X   
//     X   
//     X   
//     X   
//     X   
//     X   
//     X   
// XXXXX   
//         
//         
//         
//         
//         
//         
//         
//         
0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x00F8, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0E4
//     X   
//     X   
//     X   
//     X   
//     X   
//     X   
//     X   
//     XXXX
//     X   
//     X   
//     X   
//     X   
//     X   
//     X   
//         
//         
0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x000F, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0000, 0x0000, 
// Character 0x0E5
//     X   
//     X   
//     X   
//     X   
//     X   
//     X   
//     X   
// XXXXXXXX
//     X   
//     X   
//     X   
//     X   
//     X   
//     X   
//         
//         
0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x00FF, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0000, 0x0000, 
// Character 0x0E6
//     X   
//     X   
//     X   
//     X   
//     X   
//     X   
//     X   
// XXXXX   
//     X   
//     X   
//     X   
//     X   
//     X   
//     X   
//         
//         
0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x00F8, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0000, 0x0000, 
// Character 0x0E7
//         
//         
//         
//         
//         
//         
//         
//     XXXX
//     X   
//     X   
//     X   
//     X   
//     X   
//     X   
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x000F, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0000, 0x0000, 
// Character 0x0E8
//         
//         
//         
//         
//         
//         
//         
// XXXXXXXX
//     X   
//     X   
//     X   
//     X   
//     X   
//     X   
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x00FF, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0000, 0x0000, 
// Character 0x0E9
//         
//         
//         
//         
//         
//         
//         
// XXXXX   
//     X   
//     X   
//     X   
//     X   
//     X   
//     X   
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x00F8, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0000, 0x0000, 
// Character 0x0EA
//     X   
//     X   
//     X   
//     X   
//     X   
//     X   
//     X   
//     X   
//     X   
//     X   
//     X   
//     X   
//     X   
//     X   
//         
//         
0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0000, 0x0000, 
// Character 0x0EB
//         
//   XXXX  
//   X     
//   X     
//   X     
//   X     
//   X     
//   X     
//   X     
//   XXXX  
//         
//         
//         
//         
//         
//         
0x0000, 0x003C, 0x0020, 0x0020, 0x0020, 0x0020, 0x0020, 0x0020, 0x0020, 0x003C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0EC
//         
//         
// X       
//  X      
//   X     
//    X    
//     X   
//      X  
//       X 
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0080, 0x0040, 0x0020, 0x0010, 0x0008, 0x0004, 0x0002, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0ED
//         
//  XXXX   
//     X   
//     X   
//     X   
//     X   
//     X   
//     X   
//     X   
//  XXXX   
//         
//         
//         
//         
//         
//         
0x0000, 0x0078, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0078, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0EE
//         
//    XXX  
//   X     
//   X     
//   X     
//  X      
//   X     
//   X     
//   X     
//    XXX  
//         
//         
//         
//         
//         
//         
0x0000, 0x001C, 0x0020, 0x0020, 0x0020, 0x0040, 0x0020, 0x0020, 0x0020, 0x001C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0EF
//         
//  XXX    
//     X   
//     X   
//     X   
//      X  
//     X   
//     X   
//     X   
//  XXX    
//         
//         
//         
//         
//         
//         
0x0000, 0x0070, 0x0008, 0x0008, 0x0008, 0x0004, 0x0008, 0x0008, 0x0008, 0x0070, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0F0
//         
//         
//   XXX   
//  XXXXX  
// XXXXXXX 
// XXXXXXX 
// XXXXXXX 
//  XXXXX  
//   XXX   
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0038, 0x007C, 0x00FE, 0x00FE, 0x00FE, 0x007C, 0x0038, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0F1
//         
//    X    
//    X    
//    X    
// XXXXXXX 
//    X    
//    X    
//    X    
//    X    
//    X    
//         
//         
//         
//         
//         
//         
0x0000, 0x0010, 0x0010, 0x0010, 0x00FE, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0F2
//         
//   X X   
//   X X   
//   X X   
// XXXXXXX 
//   X X   
// XXXXXXX 
//   X X   
//   X X   
//   X X   
//         
//         
//         
//         
//         
//         
0x0000, 0x0028, 0x0028, 0x0028, 0x00FE, 0x0028, 0x00FE, 0x0028, 0x0028, 0x0028, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0F3
//         
//       X 
//       X 
//       X 
//       X 
//       X 
//       X 
//   X   X 
//  X    X 
// XXXXXXX 
//  X      
//   X     
//         
//         
//         
//         
0x0000, 0x0002, 0x0002, 0x0002, 0x0002, 0x0002, 0x0002, 0x0022, 0x0042, 0x00FE, 0x0040, 0x0020, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0F4
//         
//    XX   
//   X  X  
//  X      
//  X      
//  X      
// XXXX    
//  X      
//  X    X 
// XXXXXX  
//         
//         
//         
//         
//         
//         
0x0000, 0x0018, 0x0024, 0x0040, 0x0040, 0x0040, 0x00F0, 0x0040, 0x0042, 0x00FC, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0F5
//         
//    XX   
//   X  X  
//   X     
//    X    
//   X X   
//  X   X  
//  X   X  
//   X X   
//    X    
//     X   
//  X  X   
//   XX    
//         
//         
//         
0x0000, 0x0018, 0x0024, 0x0020, 0x0010, 0x0028, 0x0044, 0x0044, 0x0028, 0x0010, 0x0008, 0x0048, 0x0030, 0x0000, 0x0000, 0x0000, 
// Character 0x0F6
//         
//   XXX   
//  X   X  
// X XX  X 
// XX  X X 
// XX    X 
// XX  X X 
// X XX  X 
//  X   X  
//   XXX   
//         
//         
//         
//         
//         
//         
0x0000, 0x0038, 0x0044, 0x00B2, 0x00CA, 0x00C2, 0x00CA, 0x00B2, 0x0044, 0x0038, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0F7
//         
//         
//         
// XXXXXX  
// X    X  
// X    X  
// X    X  
// X    X  
// XXXXXX  
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x00FC, 0x0084, 0x0084, 0x0084, 0x0084, 0x00FC, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0F8
//         
// XXXXXXX 
// X     X 
// X     X 
// X     X 
// X     X 
// X     X 
// X     X 
// X     X 
// XXXXXXX 
//         
//         
//         
//         
//         
//         
0x0000, 0x00FE, 0x0082, 0x0082, 0x0082, 0x0082, 0x0082, 0x0082, 0x0082, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0F9
//         
//         
//         
//         
//         
//      X  
//      XX 
// XXXXXXXX
//      XX 
//      X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0004, 0x0006, 0x00FF, 0x0006, 0x0004, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0FA
//         
//         
//         
//         
//         
//   X     
//  XX     
// XXXXXXXX
//  XX     
//   X     
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0020, 0x0060, 0x00FF, 0x0060, 0x0020, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0FB
//     X   
//    XXX  
//   XXXXX 
//     X   
//     X   
//     X   
//     X   
//     X   
//     X   
//     X   
//     X   
//     X   
//     X   
//     X   
//         
//         
0x0008, 0x001C, 0x003E, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0000, 0x0000, 
// Character 0x0FC
//     X   
//     X   
//     X   
//     X   
//     X   
//     X   
//     X   
//     X   
//     X   
//     X   
//     X   
//   XXXXX 
//    XXX  
//     X   
//         
//         
0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x003E, 0x001C, 0x0008, 0x0000, 0x0000, 
// Character 0x0FD
//         
//         
// XXXXX   
// XXX     
// X X     
// X  X    
//     X   
//      X  
//       X 
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x00F8, 0x00E0, 0x00A0, 0x0090, 0x0008, 0x0004, 0x0002, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0FE
//         
//         
//         
// XXXXXXX 
//         
//         
// XXXXXXX 
//         
//         
// XXXXXXX 
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x00FE, 0x0000, 0x0000, 0x00FE, 0x0000, 0x0000, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x0FF
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x100
//   X X   
//   X X   
//   X X   
// XXXXXXX 
//   X X   
// XXXXXXX 
//   X X   
//   X X   
//   X X   
//         
//         
//         
//         
//         
//         
//         
0x0028, 0x0028, 0x0028, 0x00FE, 0x0028, 0x00FE, 0x0028, 0x0028, 0x0028, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x101
//         
//   XXXX  
//  X    X 
// X  XX X 
// X X X X 
// X X X X 
// X XXXX  
// X       
//  X      
//   XXXX  
//         
//         
//         
//         
//         
//         
0x0000, 0x003C, 0x0042, 0x009A, 0x00AA, 0x00AA, 0x00BC, 0x0080, 0x0040, 0x003C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x102
//         
//  XXXXXX 
// X  X    
// X  X    
// X  X    
// XXXXXXX 
// X  X    
// X  X    
// X  X    
// X  XXXX 
//         
//         
//         
//         
//         
//         
0x0000, 0x007E, 0x0090, 0x0090, 0x0090, 0x00FE, 0x0090, 0x0090, 0x0090, 0x009E, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x103
//         
//  XXXXX  
// X     X 
// X    XX 
// X   X X 
// X  X  X 
// X X   X 
// XX    X 
// X     X 
//  XXXXX  
//         
//         
//         
//         
//         
//         
0x0000, 0x007C, 0x0082, 0x0086, 0x008A, 0x0092, 0x00A2, 0x00C2, 0x0082, 0x007C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x104
//    X    
//   X X   
//    X    
//   XXX   
//  X   X  
// X     X 
// XXXXXXX 
// X     X 
// X     X 
// X     X 
//         
//         
//         
//         
//         
//         
0x0010, 0x0028, 0x0010, 0x0038, 0x0044, 0x0082, 0x00FE, 0x0082, 0x0082, 0x0082, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x105
//         
//   XX    
//   XX    
//    X    
//     X   
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0030, 0x0030, 0x0010, 0x0008, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x106
//         
//         
//         
//         
// XXX XX  
//    X  X 
//  XXXXXX 
// X  X    
// X  X  X 
//  XX XX  
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x00EC, 0x0012, 0x007E, 0x0090, 0x0092, 0x006C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x107
//         
//         
//         
//         
//   XX X  
//  X  X   
// X  X X  
// X X  X  
//  X  X   
// X XX    
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0034, 0x0048, 0x0094, 0x00A4, 0x0048, 0x00B0, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x108
//   XX    
//  X  X   
//   XX    
//         
//  XXXX   
//      X  
//  XXXXX  
// X    X  
// X    X  
//  XXXX X 
//         
//         
//         
//         
//         
//         
0x0030, 0x0048, 0x0030, 0x0000, 0x0078, 0x0004, 0x007C, 0x0084, 0x0084, 0x007A, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x109
//         
//         
//  XXX  X 
// X   XX  
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0072, 0x008C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x10A
//         
//    XX   
//   X  X  
//   X     
//    X    
//   X X   
//  X   X  
//  X   X  
//   X X   
//    X    
//     X   
//  X  X   
//   XX    
//         
//         
//         
0x0000, 0x0018, 0x0024, 0x0020, 0x0010, 0x0028, 0x0044, 0x0044, 0x0028, 0x0010, 0x0008, 0x0048, 0x0030, 0x0000, 0x0000, 0x0000, 
// Character 0x10B
//         
//  X   X  
//         
//   XXX   
//  X   X  
// X     X 
// XXXXXXX 
// X     X 
// X     X 
// X     X 
//         
//         
//         
//         
//         
//         
0x0000, 0x0044, 0x0000, 0x0038, 0x0044, 0x0082, 0x00FE, 0x0082, 0x0082, 0x0082, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x10C
//         
//  X   X  
//         
//  XXXXX  
// X     X 
// X     X 
// X     X 
// X     X 
// X     X 
//  XXXXX  
//         
//         
//         
//         
//         
//         
0x0000, 0x0044, 0x0000, 0x007C, 0x0082, 0x0082, 0x0082, 0x0082, 0x0082, 0x007C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x10D
//         
//  X   X  
//         
//         
//  XXXX   
//      X  
//  XXXXX  
// X    X  
// X    X  
//  XXXX X 
//         
//         
//         
//         
//         
//         
0x0000, 0x0044, 0x0000, 0x0000, 0x0078, 0x0004, 0x007C, 0x0084, 0x0084, 0x007A, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x10E
//         
//  X  X   
//         
//         
//  XXXX   
// X    X  
// X    X  
// X    X  
// X    X  
//  XXXX   
//         
//         
//         
//         
//         
//         
0x0000, 0x0048, 0x0000, 0x0000, 0x0078, 0x0084, 0x0084, 0x0084, 0x0084, 0x0078, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x10F
//         
//  X   X  
//         
// X     X 
// X     X 
// X     X 
// X     X 
// X     X 
// X     X 
//  XXXXX  
//         
//         
//         
//         
//         
//         
0x0000, 0x0044, 0x0000, 0x0082, 0x0082, 0x0082, 0x0082, 0x0082, 0x0082, 0x007C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x110
//         
//  X  X   
//         
//         
// X    X  
// X    X  
// X    X  
// X    X  
// X   XX  
//  XXX X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0048, 0x0000, 0x0000, 0x0084, 0x0084, 0x0084, 0x0084, 0x008C, 0x0074, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x111
//         
//         
//  XXXX   
// X    X  
// X    X  
// X  XX   
// X    X  
// X    X  
// X    X  
// X XXX   
// X       
// X       
// X       
//         
//         
//         
0x0000, 0x0000, 0x0078, 0x0084, 0x0084, 0x0098, 0x0084, 0x0084, 0x0084, 0x00B8, 0x0080, 0x0080, 0x0080, 0x0000, 0x0000, 0x0000, 
// Character 0x112
//         
//    XX   
//   X  X  
//  X      
//  X      
//  X      
// XXXX    
//  X      
//  X    X 
// XXXXXX  
//         
//         
//         
//         
//         
//         
0x0000, 0x0018, 0x0024, 0x0040, 0x0040, 0x0040, 0x00F0, 0x0040, 0x0042, 0x00FC, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x113
// XX      
//  X      
//   X     
//         
//  XXXX   
//      X  
//  XXXXX  
// X    X  
// X    X  
//  XXXX X 
//         
//         
//         
//         
//         
//         
0x00C0, 0x0040, 0x0020, 0x0000, 0x0078, 0x0004, 0x007C, 0x0084, 0x0084, 0x007A, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x114
//         
//   XX    
//  X  X   
//  X  X   
//   XX    
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0030, 0x0048, 0x0048, 0x0030, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x115
//         
//         
//         
//         
//  XXX    
// X   X   
// X       
// X       
// X   X   
//  XXX    
//   X     
//    X    
//     X   
//   XX    
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0070, 0x0088, 0x0080, 0x0080, 0x0088, 0x0070, 0x0020, 0x0010, 0x0008, 0x0030, 0x0000, 0x0000, 
// Character 0x116
//     XX  
//     X   
//    X    
//         
//  XXXX   
// X    X  
// XXXXXX  
// X       
// X       
//  XXXX   
//         
//         
//         
//         
//         
//         
0x000C, 0x0008, 0x0010, 0x0000, 0x0078, 0x0084, 0x00FC, 0x0080, 0x0080, 0x0078, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x117
// XX      
//  X      
//   X     
//         
// X    X  
// X    X  
// X    X  
// X    X  
// X   XX  
//  XXX X  
//         
//         
//         
//         
//         
//         
0x00C0, 0x0040, 0x0020, 0x0000, 0x0084, 0x0084, 0x0084, 0x0084, 0x008C, 0x0074, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x118
// XX      
//  X      
//   X     
//         
//  XXXX   
// X    X  
// XXXXXX  
// X       
// X       
//  XXXX   
//         
//         
//         
//         
//         
//         
0x00C0, 0x0040, 0x0020, 0x0000, 0x0078, 0x0084, 0x00FC, 0x0080, 0x0080, 0x0078, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x119
//         
//  X   X  
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0044, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x11A
// XX      
//  X      
//   X     
//         
//  XXXX   
// X    X  
// X    X  
// X    X  
// X    X  
//  XXXX   
//         
//         
//         
//         
//         
//         
0x00C0, 0x0040, 0x0020, 0x0000, 0x0078, 0x0084, 0x0084, 0x0084, 0x0084, 0x0078, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x11B
// XX      
//  X      
//   X     
//         
//   XX    
//    X    
//    X    
//    X    
//    X    
//   XXX   
//         
//         
//         
//         
//         
//         
0x00C0, 0x0040, 0x0020, 0x0000, 0x0030, 0x0010, 0x0010, 0x0010, 0x0010, 0x0038, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x11C
//  XX  X  
// X  XX   
//         
// X     X 
// XX    X 
// X X   X 
// X  X  X 
// X   X X 
// X    XX 
// X     X 
//         
//         
//         
//         
//         
//         
0x0064, 0x0098, 0x0000, 0x0082, 0x00C2, 0x00A2, 0x0092, 0x008A, 0x0086, 0x0082, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x11D
//  XX   X 
// X  X  X 
// X   XX  
//         
// X XXX   
// XX   X  
// X    X  
// X    X  
// X    X  
// X    X  
//         
//         
//         
//         
//         
//         
0x0062, 0x0092, 0x008C, 0x0000, 0x00B8, 0x00C4, 0x0084, 0x0084, 0x0084, 0x0084, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x11E
//  XX  X  
// X  XX   
//         
//   XXX   
//  X   X  
// X     X 
// XXXXXXX 
// X     X 
// X     X 
// X     X 
//         
//         
//         
//         
//         
//         
0x0064, 0x0098, 0x0000, 0x0038, 0x0044, 0x0082, 0x00FE, 0x0082, 0x0082, 0x0082, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x11F
//         
//   XXXX  
//  X    X 
// X       
// X       
// X       
// X       
// X       
//  X    X 
//   XXXX  
//    X    
//     X   
//      X  
//    XX   
//         
//         
0x0000, 0x003C, 0x0042, 0x0080, 0x0080, 0x0080, 0x0080, 0x0080, 0x0042, 0x003C, 0x0010, 0x0008, 0x0004, 0x0018, 0x0000, 0x0000, 
// Character 0x120
//  XX  X  
// X  XX   
//         
//   XXX   
//  X   X  
// X     X 
// X     X 
// X     X 
//  X   X  
//   XXX   
//         
//         
//         
//         
//         
//         
0x0064, 0x0098, 0x0000, 0x0038, 0x0044, 0x0082, 0x0082, 0x0082, 0x0044, 0x0038, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x121
//  XX   X 
// X  X  X 
// X   XX  
//         
//  XXXX   
//      X  
//  XXXXX  
// X    X  
// X    X  
//  XXXX X 
//         
//         
//         
//         
//         
//         
0x0062, 0x0092, 0x008C, 0x0000, 0x0078, 0x0004, 0x007C, 0x0084, 0x0084, 0x007A, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x122
//  XX   X 
// X  X  X 
// X   XX  
//         
//  XXXX   
// X    X  
// X    X  
// X    X  
// X    X  
//  XXXX   
//         
//         
//         
//         
//         
//         
0x0062, 0x0092, 0x008C, 0x0000, 0x0078, 0x0084, 0x0084, 0x0084, 0x0084, 0x0078, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x123
//  XX  XX 
//    XX   
//         
// XXXXXXX 
//      X  
//     X   
//    X    
//   X     
//  X      
// XXXXXXX 
//         
//         
//         
//         
//         
//         
0x0066, 0x0018, 0x0000, 0x00FE, 0x0004, 0x0008, 0x0010, 0x0020, 0x0040, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x124
//     XX  
//     X   
//    X    
//   XXXX  
//  X    X 
// X       
// X       
// X       
//  X    X 
//   XXXX  
//         
//         
//         
//         
//         
//         
0x000C, 0x0008, 0x0010, 0x003C, 0x0042, 0x0080, 0x0080, 0x0080, 0x0042, 0x003C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x125
//  XX  XX 
//    XX   
//         
//   XXXX  
//  X    X 
// X       
// X       
// X       
//  X    X 
//   XXXX  
//         
//         
//         
//         
//         
//         
0x0066, 0x0018, 0x0000, 0x003C, 0x0042, 0x0080, 0x0080, 0x0080, 0x0042, 0x003C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x126
//  XX  XX 
//    XX   
//         
//  XXXXX  
// X     X 
// X       
//  XXXXX  
//       X 
// X     X 
//  XXXXX  
//         
//         
//         
//         
//         
//         
0x0066, 0x0018, 0x0000, 0x007C, 0x0082, 0x0080, 0x007C, 0x0002, 0x0082, 0x007C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x127
//         
// XX  XX  
//   XX    
//         
// XXXXXX  
//     X   
//    X    
//   X     
//  X      
// XXXXXXX 
//         
//         
//         
//         
//         
//         
0x0000, 0x00CC, 0x0030, 0x0000, 0x00FC, 0x0008, 0x0010, 0x0020, 0x0040, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x128
//     XX  
//     X   
//    X    
//         
//  XXXX   
// X    X  
// X       
// X       
// X    X  
//  XXXX   
//         
//         
//         
//         
//         
//         
0x000C, 0x0008, 0x0010, 0x0000, 0x0078, 0x0084, 0x0080, 0x0080, 0x0084, 0x0078, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x129
//         
// XX  XX  
//   XX    
//         
//  XXXX   
// X    X  
// X       
// X       
// X    X  
//  XXXX   
//         
//         
//         
//         
//         
//         
0x0000, 0x00CC, 0x0030, 0x0000, 0x0078, 0x0084, 0x0080, 0x0080, 0x0084, 0x0078, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x12A
//         
// XX  XX  
//   XX    
//         
//  XXXX   
// X    X  
//  XX     
//    XX   
// X    X  
//  XXXX   
//         
//         
//         
//         
//         
//         
0x0000, 0x00CC, 0x0030, 0x0000, 0x0078, 0x0084, 0x0060, 0x0018, 0x0084, 0x0078, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x12B
//         
//    X    
//  XXXXXX 
// X  X    
// X  X    
//  XXXXX  
//    X  X 
//    X  X 
// XXXXXX  
//    X    
//         
//         
//         
//         
//         
//         
0x0000, 0x0010, 0x007E, 0x0090, 0x0090, 0x007C, 0x0012, 0x0012, 0x00FC, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x12C
//         
// X     X 
//  X   X  
//   XXX   
//  X   X  
// X     X 
//  X   X  
//   XXX   
//  X   X  
// X     X 
//         
//         
//         
//         
//         
//         
0x0000, 0x0082, 0x0044, 0x0038, 0x0044, 0x0082, 0x0044, 0x0038, 0x0044, 0x0082, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x12D
//         
//   XXXX  
//   X     
//   X     
//   X     
//   X     
//   X     
//   X     
//   X     
//   XXXX  
//         
//         
//         
//         
//         
//         
0x0000, 0x003C, 0x0020, 0x0020, 0x0020, 0x0020, 0x0020, 0x0020, 0x0020, 0x003C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x12E
//         
//         
// X       
//  X      
//   X     
//    X    
//     X   
//      X  
//       X 
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0080, 0x0040, 0x0020, 0x0010, 0x0008, 0x0004, 0x0002, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x12F
//         
//  XXXX   
//     X   
//     X   
//     X   
//     X   
//     X   
//     X   
//     X   
//  XXXX   
//         
//         
//         
//         
//         
//         
0x0000, 0x0078, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0078, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x130
//         
//    XXX  
//   X     
//   X     
//   X     
//  X      
//   X     
//   X     
//   X     
//    XXX  
//         
//         
//         
//         
//         
//         
0x0000, 0x001C, 0x0020, 0x0020, 0x0020, 0x0040, 0x0020, 0x0020, 0x0020, 0x001C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x131
//         
//    X    
//    X    
//    X    
//         
//         
//    X    
//    X    
//    X    
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0010, 0x0010, 0x0010, 0x0000, 0x0000, 0x0010, 0x0010, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x132
//         
//  XXX    
//     X   
//     X   
//     X   
//      X  
//     X   
//     X   
//     X   
//  XXX    
//         
//         
//         
//         
//         
//         
0x0000, 0x0070, 0x0008, 0x0008, 0x0008, 0x0004, 0x0008, 0x0008, 0x0008, 0x0070, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x133
//         
//  X      
// X X   X 
//  X   X  
//     X   
//    X    
//   X     
//  X   X  
// X   X X 
//      X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0040, 0x00A2, 0x0044, 0x0008, 0x0010, 0x0020, 0x0044, 0x008A, 0x0004, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x134
//         
//  XXX    
// X   X   
// X   X   
//  X X    
//   X     
//  X X  X 
// X   XX  
// X   XX  
//  XXX  X 
//         
//         
//         
//         
//         
//         
0x0000, 0x0070, 0x0088, 0x0088, 0x0050, 0x0020, 0x0052, 0x008C, 0x008C, 0x0072, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x135
//         
//    XX   
//    XX   
//    X    
//   X     
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0018, 0x0018, 0x0010, 0x0020, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x136
//         
//    X    
//   X X   
//  X   X  
// X     X 
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0010, 0x0028, 0x0044, 0x0082, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x137
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
// XXXXXXXX
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x00FF, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x138
//         
//     X   
//         
//     X   
//     X   
//   XX    
//  X      
//  X    X 
//  X    X 
//   XXXX  
//         
//         
//         
//         
//         
//         
0x0000, 0x0008, 0x0000, 0x0008, 0x0008, 0x0030, 0x0040, 0x0042, 0x0042, 0x003C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x139
//         
//    X    
//    X    
//         
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//         
//         
//         
//         
//         
//         
0x0000, 0x0010, 0x0010, 0x0000, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x13A
//     X   
//     X   
//     X   
//     X   
//     X   
//     X   
//     X   
//     X   
//     X   
//     X   
//     X   
//     X   
//     X   
//     X   
//         
//         
0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0000, 0x0000, 
// Character 0x13B
//         
//     XX  
//     X   
//    X    
//   X     
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x000C, 0x0008, 0x0010, 0x0020, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x13C
//         
// XXXXX   
//  X   X  
//  X    X 
//  X    X 
// XXXX  X 
//  X    X 
//  X    X 
//  X   X  
// XXXXX   
//         
//         
//         
//         
//         
//         
0x0000, 0x00F8, 0x0044, 0x0042, 0x0042, 0x00F2, 0x0042, 0x0042, 0x0044, 0x00F8, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x13D
//         
// XXX     
//  X      
//  XXXXX  
//  X    X 
//  X    X 
//  X    X 
//  XXXXX  
//  X      
// XXX     
//         
//         
//         
//         
//         
//         
0x0000, 0x00E0, 0x0040, 0x007C, 0x0042, 0x0042, 0x0042, 0x007C, 0x0040, 0x00E0, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x13E
//         
//  X X    
//   X     
//  X X    
//    XX   
//   X  X  
//  X   X  
//  X   X  
//  X   X  
//   XXX   
//         
//         
//         
//         
//         
//         
0x0000, 0x0050, 0x0020, 0x0050, 0x0018, 0x0024, 0x0044, 0x0044, 0x0044, 0x0038, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x13F
//         
// XX      
//  X      
//  X      
//  X XXX  
//  XX   X 
//  X    X 
//  X    X 
//  XX   X 
//  X XXX  
//  X      
//  X      
//  X      
//         
//         
//         
0x0000, 0x00C0, 0x0040, 0x0040, 0x005C, 0x0062, 0x0042, 0x0042, 0x0062, 0x005C, 0x0040, 0x0040, 0x0040, 0x0000, 0x0000, 0x0000, 
// Character 0x140
//   XX    
//    XX   
//         
//   XXX   
//  X   X  
// X     X 
// XXXXXXX 
// X     X 
// X     X 
// X     X 
//         
//         
//         
//         
//         
//         
0x0030, 0x0018, 0x0000, 0x0038, 0x0044, 0x0082, 0x00FE, 0x0082, 0x0082, 0x0082, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x141
//    XX   
//   XX    
//         
//   XXX   
//  X   X  
// X     X 
// XXXXXXX 
// X     X 
// X     X 
// X     X 
//         
//         
//         
//         
//         
//         
0x0018, 0x0030, 0x0000, 0x0038, 0x0044, 0x0082, 0x00FE, 0x0082, 0x0082, 0x0082, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x142
//   XX    
// XX  XX  
//         
//   XXX   
//  X   X  
// X     X 
// XXXXXXX 
// X     X 
// X     X 
// X     X 
//         
//         
//         
//         
//         
//         
0x0030, 0x00CC, 0x0000, 0x0038, 0x0044, 0x0082, 0x00FE, 0x0082, 0x0082, 0x0082, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x143
//  XX  X  
// X  XX   
//         
//   XXX   
//  X   X  
// X     X 
// XXXXXXX 
// X     X 
// X     X 
// X     X 
//         
//         
//         
//         
//         
//         
0x0064, 0x0098, 0x0000, 0x0038, 0x0044, 0x0082, 0x00FE, 0x0082, 0x0082, 0x0082, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x144
//         
//   XXX   
//  X   X  
// X     X 
// X     X 
// X     X 
// XXXXXXX 
// X     X 
// X     X 
// X     X 
//    XX   
//     X   
//      X  
//         
//         
//         
0x0000, 0x0038, 0x0044, 0x0082, 0x0082, 0x0082, 0x00FE, 0x0082, 0x0082, 0x0082, 0x0018, 0x0008, 0x0004, 0x0000, 0x0000, 0x0000, 
// Character 0x145
//   XX    
//    XX   
//         
// XXXXXXX 
// X       
// X       
// XXXX    
// X       
// X       
// XXXXXXX 
//         
//         
//         
//         
//         
//         
0x0030, 0x0018, 0x0000, 0x00FE, 0x0080, 0x0080, 0x00F0, 0x0080, 0x0080, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x146
//    XX   
//   XX    
//         
// XXXXXXX 
// X       
// X       
// XXXX    
// X       
// X       
// XXXXXXX 
//         
//         
//         
//         
//         
//         
0x0018, 0x0030, 0x0000, 0x00FE, 0x0080, 0x0080, 0x00F0, 0x0080, 0x0080, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x147
//  XX  X  
// X  XX   
//         
// XXXXXXX 
// X       
// X       
// XXX     
// X       
// X       
// XXXXXXX 
//         
//         
//         
//         
//         
//         
0x0064, 0x0098, 0x0000, 0x00FE, 0x0080, 0x0080, 0x00E0, 0x0080, 0x0080, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x148
//         
//  X   X  
//         
// XXXXXXX 
// X       
// X       
// XXX     
// X       
// X       
// XXXXXXX 
//         
//         
//         
//         
//         
//         
0x0000, 0x0044, 0x0000, 0x00FE, 0x0080, 0x0080, 0x00E0, 0x0080, 0x0080, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x149
//         
// XXXXXXX 
// X       
// X       
// X       
// XXXX    
// X       
// X       
// X       
// XXXXXXX 
//    XX   
//     X   
//      X  
//         
//         
//         
0x0000, 0x00FE, 0x0080, 0x0080, 0x0080, 0x00F0, 0x0080, 0x0080, 0x0080, 0x00FE, 0x0018, 0x0008, 0x0004, 0x0000, 0x0000, 0x0000, 
// Character 0x14A
// X    X  
//  XXXX   
//         
//  XXXXX  
// X       
// X       
// X  XXXX 
// X     X 
//  X    X 
//   XXXX  
//         
//         
//         
//         
//         
//         
0x0084, 0x0078, 0x0000, 0x007C, 0x0080, 0x0080, 0x009E, 0x0082, 0x0042, 0x003C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x14B
//   XX    
//    XX   
//         
//  XXXXX  
//    X    
//    X    
//    X    
//    X    
//    X    
//  XXXXX  
//         
//         
//         
//         
//         
//         
0x0030, 0x0018, 0x0000, 0x007C, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x007C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x14C
//    XX   
//   XX    
//         
//  XXXXX  
//    X    
//    X    
//    X    
//    X    
//    X    
//  XXXXX  
//         
//         
//         
//         
//         
//         
0x0018, 0x0030, 0x0000, 0x007C, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x007C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x14D
//   XX    
// XX  XX  
//         
//  XXXXX  
//    X    
//    X    
//    X    
//    X    
//    X    
//  XXXXX  
//         
//         
//         
//         
//         
//         
0x0030, 0x00CC, 0x0000, 0x007C, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x007C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x14E
//  XX  X  
// X  XX   
//         
//  XXXXX  
//    X    
//    X    
//    X    
//    X    
//    X    
//  XXXXX  
//         
//         
//         
//         
//         
//         
0x0064, 0x0098, 0x0000, 0x007C, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x007C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x14F
//         
//   XX    
//         
//  XXXXX  
//    X    
//    X    
//    X    
//    X    
//    X    
//  XXXXX  
//         
//         
//         
//         
//         
//         
0x0000, 0x0030, 0x0000, 0x007C, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x007C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x150
//         
//  X   X  
//         
//  XXXXX  
//    X    
//    X    
//    X    
//    X    
//    X    
//  XXXXX  
//         
//         
//         
//         
//         
//         
0x0000, 0x0044, 0x0000, 0x007C, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x007C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x151
//    XX   
//   XX    
//         
// X     X 
// XX    X 
// X X   X 
// X  X  X 
// X   X X 
// X    XX 
// X     X 
//         
//         
//         
//         
//         
//         
0x0018, 0x0030, 0x0000, 0x0082, 0x00C2, 0x00A2, 0x0092, 0x008A, 0x0086, 0x0082, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x152
//   XX    
//    XX   
//         
//   XXX   
//  X   X  
// X     X 
// X     X 
// X     X 
//  X   X  
//   XXX   
//         
//         
//         
//         
//         
//         
0x0030, 0x0018, 0x0000, 0x0038, 0x0044, 0x0082, 0x0082, 0x0082, 0x0044, 0x0038, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x153
//    XX   
//   XX    
//         
//   XXX   
//  X   X  
// X     X 
// X     X 
// X     X 
//  X   X  
//   XXX   
//         
//         
//         
//         
//         
//         
0x0018, 0x0030, 0x0000, 0x0038, 0x0044, 0x0082, 0x0082, 0x0082, 0x0044, 0x0038, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x154
//   XX    
// XX  XX  
//         
//   XXX   
//  X   X  
// X     X 
// X     X 
// X     X 
//  X   X  
//   XXX   
//         
//         
//         
//         
//         
//         
0x0030, 0x00CC, 0x0000, 0x0038, 0x0044, 0x0082, 0x0082, 0x0082, 0x0044, 0x0038, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x155
//    XX   
//   XX    
//         
//  XXXXX  
// X     X 
// X       
//  XXXXX  
//       X 
// X     X 
//  XXXXX  
//         
//         
//         
//         
//         
//         
0x0018, 0x0030, 0x0000, 0x007C, 0x0082, 0x0080, 0x007C, 0x0002, 0x0082, 0x007C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x156
//         
//  XXXXX  
// X     X 
// X       
// X       
//  XXXXX  
//       X 
//       X 
// X     X 
//  XXXXX  
//    XX   
//     X   
//      X  
//         
//         
//         
0x0000, 0x007C, 0x0082, 0x0080, 0x0080, 0x007C, 0x0002, 0x0002, 0x0082, 0x007C, 0x0018, 0x0008, 0x0004, 0x0000, 0x0000, 0x0000, 
// Character 0x157
//   XX    
//    XX   
//         
// X     X 
// X     X 
// X     X 
// X     X 
// X     X 
// X     X 
//  XXXXX  
//         
//         
//         
//         
//         
//         
0x0030, 0x0018, 0x0000, 0x0082, 0x0082, 0x0082, 0x0082, 0x0082, 0x0082, 0x007C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x158
//    XX   
//   XX    
//         
// X     X 
// X     X 
// X     X 
// X     X 
// X     X 
// X     X 
//  XXXXX  
//         
//         
//         
//         
//         
//         
0x0018, 0x0030, 0x0000, 0x0082, 0x0082, 0x0082, 0x0082, 0x0082, 0x0082, 0x007C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x159
//  XX  X  
// X  XX   
//         
// X     X 
// X     X 
// X     X 
// X     X 
// X     X 
// X     X 
//  XXXXX  
//         
//         
//         
//         
//         
//         
0x0064, 0x0098, 0x0000, 0x0082, 0x0082, 0x0082, 0x0082, 0x0082, 0x0082, 0x007C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x15A
//   XX    
//    XX   
// X     X 
// X     X 
//  X   X  
//   X X   
//    X    
//    X    
//    X    
//    X    
//         
//         
//         
//         
//         
//         
0x0030, 0x0018, 0x0082, 0x0082, 0x0044, 0x0028, 0x0010, 0x0010, 0x0010, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x15B
//         
//   X X   
// X     X 
// X     X 
//  X   X  
//   X X   
//    X    
//    X    
//    X    
//    X    
//         
//         
//         
//         
//         
//         
0x0000, 0x0028, 0x0082, 0x0082, 0x0044, 0x0028, 0x0010, 0x0010, 0x0010, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x15C
//    XX   
//   XX    
//         
// XXXXXXX 
//      X  
//     X   
//    X    
//   X     
//  X      
// XXXXXXX 
//         
//         
//         
//         
//         
//         
0x0018, 0x0030, 0x0000, 0x00FE, 0x0004, 0x0008, 0x0010, 0x0020, 0x0040, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x15D
//         
//    XX   
//         
// XXXXXXX 
//      X  
//     X   
//    X    
//   X     
//  X      
// XXXXXXX 
//         
//         
//         
//         
//         
//         
0x0000, 0x0018, 0x0000, 0x00FE, 0x0004, 0x0008, 0x0010, 0x0020, 0x0040, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x15E
//     XX  
//     X   
//    X    
//         
//  XXX    
//     X   
//  XXXX   
// X   X   
// X   X   
//  XXX X  
//         
//         
//         
//         
//         
//         
0x000C, 0x0008, 0x0010, 0x0000, 0x0070, 0x0008, 0x0078, 0x0088, 0x0088, 0x0074, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x15F
//   X     
//  X X    
// X   X   
//         
//  XXXX   
//      X  
//  XXXXX  
// X    X  
// X    X  
//  XXXX X 
//         
//         
//         
//         
//         
//         
0x0020, 0x0050, 0x0088, 0x0000, 0x0078, 0x0004, 0x007C, 0x0084, 0x0084, 0x007A, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x160
//         
//         
//         
//         
//  XXXX   
//      X  
//  XXXXX  
// X    X  
// X    X  
//  XXXX X 
//   XX    
//    XX   
//      X  
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0078, 0x0004, 0x007C, 0x0084, 0x0084, 0x007A, 0x0030, 0x0018, 0x0004, 0x0000, 0x0000, 0x0000, 
// Character 0x161
//   X     
//  X X    
// X   X   
//         
//  XXXX   
// X    X  
// XXXXXX  
// X       
// X       
//  XXXX   
//         
//         
//         
//         
//         
//         
0x0020, 0x0050, 0x0088, 0x0000, 0x0078, 0x0084, 0x00FC, 0x0080, 0x0080, 0x0078, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x162
//         
//  X  X   
//         
//         
//  XXXX   
// X    X  
// XXXXXX  
// X       
// X       
//  XXXX   
//         
//         
//         
//         
//         
//         
0x0000, 0x0048, 0x0000, 0x0000, 0x0078, 0x0084, 0x00FC, 0x0080, 0x0080, 0x0078, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x163
//         
//         
//         
//         
//  XXXX   
// X    X  
// XXXXXX  
// X       
// X       
//  XXXX   
//   XX    
//    XX   
//      X  
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0078, 0x0084, 0x00FC, 0x0080, 0x0080, 0x0078, 0x0030, 0x0018, 0x0004, 0x0000, 0x0000, 0x0000, 
// Character 0x164
//         
// X    X  
//  XXXX   
//         
//  XXX X  
// X   XX  
// X    X  
// X    X  
// X   XX  
//  XXX X  
//      X  
// X    X  
//  XXXX   
//         
//         
//         
0x0000, 0x0084, 0x0078, 0x0000, 0x0074, 0x008C, 0x0084, 0x0084, 0x008C, 0x0074, 0x0004, 0x0084, 0x0078, 0x0000, 0x0000, 0x0000, 
// Character 0x165
//     XX  
//     X   
//    X    
//         
//   XX    
//    X    
//    X    
//    X    
//    X    
//   XXX   
//         
//         
//         
//         
//         
//         
0x000C, 0x0008, 0x0010, 0x0000, 0x0030, 0x0010, 0x0010, 0x0010, 0x0010, 0x0038, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x166
//    X    
//   X X   
//  X   X  
//         
//   XX    
//    X    
//    X    
//    X    
//    X    
//   XXX   
//         
//         
//         
//         
//         
//         
0x0010, 0x0028, 0x0044, 0x0000, 0x0030, 0x0010, 0x0010, 0x0010, 0x0010, 0x0038, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x167
//  XX   X 
// X  X  X 
// X   XX  
//         
//   XX    
//    X    
//    X    
//    X    
//    X    
//   XXX   
//         
//         
//         
//         
//         
//         
0x0062, 0x0092, 0x008C, 0x0000, 0x0030, 0x0010, 0x0010, 0x0010, 0x0010, 0x0038, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x168
//         
//  X  X   
//         
//         
//   XX    
//    X    
//    X    
//    X    
//    X    
//   XXX   
//         
//         
//         
//         
//         
//         
0x0000, 0x0048, 0x0000, 0x0000, 0x0030, 0x0010, 0x0010, 0x0010, 0x0010, 0x0038, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x169
//     XX  
//     X   
//    X    
//         
// X XXX   
// XX   X  
// X    X  
// X    X  
// X    X  
// X    X  
//         
//         
//         
//         
//         
//         
0x000C, 0x0008, 0x0010, 0x0000, 0x00B8, 0x00C4, 0x0084, 0x0084, 0x0084, 0x0084, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x16A
//     XX  
//     X   
//    X    
//         
//  XXXX   
// X    X  
// X    X  
// X    X  
// X    X  
//  XXXX   
//         
//         
//         
//         
//         
//         
0x000C, 0x0008, 0x0010, 0x0000, 0x0078, 0x0084, 0x0084, 0x0084, 0x0084, 0x0078, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x16B
//   X     
//  X X    
// X   X   
//         
//  XXXX   
// X    X  
// X    X  
// X    X  
// X    X  
//  XXXX   
//         
//         
//         
//         
//         
//         
0x0020, 0x0050, 0x0088, 0x0000, 0x0078, 0x0084, 0x0084, 0x0084, 0x0084, 0x0078, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x16C
//     XX  
//     X   
//    X    
//         
//  XXXX   
// X    X  
//  XX     
//    XX   
// X    X  
//  XXXX   
//         
//         
//         
//         
//         
//         
0x000C, 0x0008, 0x0010, 0x0000, 0x0078, 0x0084, 0x0060, 0x0018, 0x0084, 0x0078, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x16D
//         
//         
//         
//         
//  XXXX   
// X    X  
//  XX     
//    XX   
// X    X  
//  XXXX   
//   XX    
//    XX   
//      X  
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0078, 0x0084, 0x0060, 0x0018, 0x0084, 0x0078, 0x0030, 0x0018, 0x0004, 0x0000, 0x0000, 0x0000, 
// Character 0x16E
//     XX  
//     X   
//    X    
//         
// X    X  
// X    X  
// X    X  
// X    X  
// X   XX  
//  XXX X  
//         
//         
//         
//         
//         
//         
0x000C, 0x0008, 0x0010, 0x0000, 0x0084, 0x0084, 0x0084, 0x0084, 0x008C, 0x0074, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x16F
//   X     
//  X X    
// X   X   
//         
// X    X  
// X    X  
// X    X  
// X    X  
// X   XX  
//  XXX X  
//         
//         
//         
//         
//         
//         
0x0020, 0x0050, 0x0088, 0x0000, 0x0084, 0x0084, 0x0084, 0x0084, 0x008C, 0x0074, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x170
//  XX   X 
// X  X  X 
// X   XX  
//         
// X    X  
// X    X  
// X    X  
// X    X  
// X   XX  
//  XXX X  
//         
//         
//         
//         
//         
//         
0x0062, 0x0092, 0x008C, 0x0000, 0x0084, 0x0084, 0x0084, 0x0084, 0x008C, 0x0074, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x171
//     XX  
//     X   
//    X    
//         
// X    X  
// X    X  
// X    X  
// X    X  
// X   XX  
//  XXX X  
//      X  
// X    X  
//  XXXX   
//         
//         
//         
0x000C, 0x0008, 0x0010, 0x0000, 0x0084, 0x0084, 0x0084, 0x0084, 0x008C, 0x0074, 0x0004, 0x0084, 0x0078, 0x0000, 0x0000, 0x0000, 
// Character 0x172
//         
//  X  X   
//         
//         
// X    X  
// X    X  
// X    X  
// X    X  
// X   XX  
//  XXX X  
//      X  
// X    X  
//  XXXX   
//         
//         
//         
0x0000, 0x0048, 0x0000, 0x0000, 0x0084, 0x0084, 0x0084, 0x0084, 0x008C, 0x0074, 0x0004, 0x0084, 0x0078, 0x0000, 0x0000, 0x0000, 
// Character 0x173
//     XX  
//     X   
//    X    
//         
// XXXXXX  
//     X   
//    X    
//   X     
//  X      
// XXXXXXX 
//         
//         
//         
//         
//         
//         
0x000C, 0x0008, 0x0010, 0x0000, 0x00FC, 0x0008, 0x0010, 0x0020, 0x0040, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x174
//         
//         
//   XX    
//         
// XXXXXX  
//     X   
//    X    
//   X     
//  X      
// XXXXXXX 
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0030, 0x0000, 0x00FC, 0x0008, 0x0010, 0x0020, 0x0040, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x175
// XX      
//  X      
//   X     
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x00C0, 0x0040, 0x0020, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x176
//     XX  
//     X   
//    X    
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x000C, 0x0008, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x177
//    X    
//   X X   
//  X   X  
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0010, 0x0028, 0x0044, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x178
//  XX   X 
// X  X  X 
// X   XX  
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0062, 0x0092, 0x008C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x179
//  XX  XX 
//    XX   
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0066, 0x0018, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x17A
//         
//   XX    
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0030, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x17B
//         
//  X   X  
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0044, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x17C
//         
//  X   X  
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0044, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x17D
//   XX    
//  X  X   
//   XX    
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0030, 0x0048, 0x0030, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x17E
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//    XX   
//     X   
//      X  
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0018, 0x0008, 0x0004, 0x0000, 0x0000, 0x0000, 
// Character 0x17F
//    XX   
//   XX    
// X     X 
// X     X 
//  X   X  
//   X X   
//    X    
//    X    
//    X    
//    X    
//         
//         
//         
//         
//         
//         
0x0018, 0x0030, 0x0082, 0x0082, 0x0044, 0x0028, 0x0010, 0x0010, 0x0010, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x180
//         
// X     X 
//  X   X  
//   X X   
//    X    
//   XXX   
//  X   X  
//  X   X  
//  X   X  
//   XXX   
//         
//         
//         
//         
//         
//         
0x0000, 0x0082, 0x0044, 0x0028, 0x0010, 0x0038, 0x0044, 0x0044, 0x0044, 0x0038, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x181
//         
//         
//    X    
//    X    
//  XXXXX  
// X  X  X 
// X  X    
// X  X    
// X  X  X 
//  XXXXX  
//    X    
//    X    
//         
//         
//         
//         
0x0000, 0x0000, 0x0010, 0x0010, 0x007C, 0x0092, 0x0090, 0x0090, 0x0092, 0x007C, 0x0010, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x182
//         
// X     X 
// X     X 
//  X   X  
//   X X   
//    X    
// XXXXXXX 
//    X    
// XXXXXXX 
//    X    
//         
//         
//         
//         
//         
//         
0x0000, 0x0082, 0x0082, 0x0044, 0x0028, 0x0010, 0x00FE, 0x0010, 0x00FE, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x183
//         
//         
//         
//         
// X    X  
//  X    X 
//  X    X 
// X   XX  
// X XX    
// XX      
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0084, 0x0042, 0x0042, 0x008C, 0x00B0, 0x00C0, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x184
//         
//         
//    X  X 
//   X  X  
//  X  X   
// X  X    
//  X  X   
//   X  X  
//    X  X 
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0012, 0x0024, 0x0048, 0x0090, 0x0048, 0x0024, 0x0012, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x185
//  X    X 
// X X  X  
//  X  X   
//    X    
//   X     
//  X      
// X       
//   X  X  
//  X XX X 
//   X  X  
//         
//         
//         
//         
//         
//         
0x0042, 0x00A4, 0x0048, 0x0010, 0x0020, 0x0040, 0x0080, 0x0024, 0x005A, 0x0024, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x186
//         
//         
//         
//         
//  X   X  
//   X X   
//    X    
//   X X   
//  X   X  
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0044, 0x0028, 0x0010, 0x0028, 0x0044, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x187
//         
//  XXXXXX 
// X X  X  
// X X  X  
//  XX  X  
//   X  X  
//   X  X  
//   X  X  
//   X  X  
//   X  X  
//         
//         
//         
//         
//         
//         
0x0000, 0x007E, 0x00A4, 0x00A4, 0x0064, 0x0024, 0x0024, 0x0024, 0x0024, 0x0024, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x188
//         
//         
// X  X    
//  X  X   
//   X  X  
//    X  X 
//   X  X  
//  X  X   
// X  X    
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0090, 0x0048, 0x0024, 0x0012, 0x0024, 0x0048, 0x0090, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x189
//         
//  X      
// XX      
//  X    X 
//  X   X  
// XXX X   
//    X    
//   X  X  
//  X  XX  
// X    X  
//      X  
//     XXX 
//         
//         
//         
//         
0x0000, 0x0040, 0x00C0, 0x0042, 0x0044, 0x00E8, 0x0010, 0x0024, 0x004C, 0x0084, 0x0004, 0x000E, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x18A
//         
//  X      
// XX      
//  X    X 
//  X   X  
// XXX X   
//    X    
//   X XX  
//  X X  X 
// X    X  
//     X   
//    XXXX 
//         
//         
//         
//         
0x0000, 0x0040, 0x00C0, 0x0042, 0x0044, 0x00E8, 0x0010, 0x002C, 0x0052, 0x0084, 0x0008, 0x001E, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x18B
//         
//  X      
// XX      
//  X    X 
//  X   X  
// XXX X   
//    X    
//   XXXXX 
//  X   X  
// X   X   
//   X  X  
//    XX   
//         
//         
//         
//         
0x0000, 0x0040, 0x00C0, 0x0042, 0x0044, 0x00E8, 0x0010, 0x003E, 0x0044, 0x0088, 0x0024, 0x0018, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x18C
//         
//  X      
// XX      
//  X    X 
//  X   X  
// XXX X   
//    X    
//   X   X 
//  X   XX 
// X   X X 
//    XXXX 
//       X 
//         
//         
//         
//         
0x0000, 0x0040, 0x00C0, 0x0042, 0x0044, 0x00E8, 0x0010, 0x0022, 0x0046, 0x008A, 0x001E, 0x0002, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x18D
//         
//  XX     
// X  X    
//   X   X 
//  X   X  
// XXXXX   
//    X    
//   XXXXX 
//  X   X  
// X   X   
//   X  X  
//    XX   
//         
//         
//         
//         
0x0000, 0x0060, 0x0090, 0x0022, 0x0044, 0x00F8, 0x0010, 0x003E, 0x0044, 0x0088, 0x0024, 0x0018, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x18E
//         
// XXXXX   
//    X    
//   X   X 
// X  X X  
//  XX X   
//    X    
//   X   X 
//  X   XX 
// X   X X 
//    XXXX 
//       X 
//         
//         
//         
//         
0x0000, 0x00F8, 0x0010, 0x0022, 0x0094, 0x0068, 0x0010, 0x0022, 0x0046, 0x008A, 0x001E, 0x0002, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x18F
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x190
//         
//         
//         
//    XX   
//   X  X  
//   XXXX  
//   X  X  
//   X  X  
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0018, 0x0024, 0x003C, 0x0024, 0x0024, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x191
//         
//         
//         
//   X   X 
//   XX  X 
//   X X X 
//   X  XX 
//   X   X 
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0022, 0x0032, 0x002A, 0x0026, 0x0022, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x192
//         
//         
//         
//   XXXX  
//   X     
//   XXX   
//   X     
//   X     
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x003C, 0x0020, 0x0038, 0x0020, 0x0020, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x193
//         
//         
//         
//   X   X 
//   XX XX 
//   X X X 
//   X   X 
//   X   X 
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0022, 0x0036, 0x002A, 0x0022, 0x0022, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x194
//         
//         
//         
//   XXXXX 
//     X   
//     X   
//     X   
//     X   
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x003E, 0x0008, 0x0008, 0x0008, 0x0008, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x195
//         
//         
//         
//   XXX   
//   X  X  
//   X  X  
//   X  X  
//   XXX   
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0038, 0x0024, 0x0024, 0x0024, 0x0038, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x196
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x197
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x198
//         
//         
//         
//   XXX   
//   X     
//   XXX   
//     X   
//   XXX   
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0038, 0x0020, 0x0038, 0x0008, 0x0038, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x199
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x19A
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x19B
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x19C
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x19D
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x19E
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x19F
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1A0
//         
//         
//         
//   XXX   
//  X   X  
// X     X 
// X     X 
//  X   X  
//   X X   
// XXX XXX 
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0038, 0x0044, 0x0082, 0x0082, 0x0044, 0x0028, 0x00EE, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1A1
//         
// XXXX    
// X       
// X       
// X       
// X       
// X       
// X       
// X       
// XXXX    
//         
//         
//         
//         
//         
//         
0x0000, 0x00F0, 0x0080, 0x0080, 0x0080, 0x0080, 0x0080, 0x0080, 0x0080, 0x00F0, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1A2
//         
// XXXXX   
//  X   X  
//  X    X 
//  X    X 
// XXXX  X 
//  X    X 
//  X    X 
//  X   X  
// XXXXX   
//         
//         
//         
//         
//         
//         
0x0000, 0x00F8, 0x0044, 0x0042, 0x0042, 0x00F2, 0x0042, 0x0042, 0x0044, 0x00F8, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1A3
//         
//         
//   XXX   
//  X  X   
//  X  X   
//   XX X  
//         
//         
// XXXXXXX 
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0038, 0x0048, 0x0048, 0x0034, 0x0000, 0x0000, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1A4
//         
//  X   X  
// XXXXXXX 
//  X   X  
//  X   X  
//  XXXXX  
//  X   X  
//  X   X  
//  X   X  
//  X   X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0044, 0x00FE, 0x0044, 0x0044, 0x007C, 0x0044, 0x0044, 0x0044, 0x0044, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1A5
//         
//         
//         
// X       
//  X      
//   X     
//    X    
//     X   
//      X  
//       X 
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0080, 0x0040, 0x0020, 0x0010, 0x0008, 0x0004, 0x0002, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1A6
//         
// X     X 
// X     X 
// X     X 
// X     X 
// X     X 
// X     X 
// X X   X 
// X X   X 
// X  XXX  
//         
//         
//         
//         
//         
//         
0x0000, 0x0082, 0x0082, 0x0082, 0x0082, 0x0082, 0x0082, 0x00A2, 0x00A2, 0x009C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1A7
//         
// X       
// X       
// X       
// X   XX  
// X   XX  
// X       
// X       
// X       
// XXXXXXX 
//         
//         
//         
//         
//         
//         
0x0000, 0x0080, 0x0080, 0x0080, 0x008C, 0x008C, 0x0080, 0x0080, 0x0080, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1A8
//         
//  X      
//  X X    
//  XX     
//  X      
// XX      
//  X      
//  X      
//  X      
//  XXXXXX 
//         
//         
//         
//         
//         
//         
0x0000, 0x0040, 0x0050, 0x0060, 0x0040, 0x00C0, 0x0040, 0x0040, 0x0040, 0x007E, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1A9
//         
//   XXX   
//  X      
//  X      
//  X      
// X       
//  X      
//  X      
//  X      
//   XXX   
//         
//         
//         
//         
//         
//         
0x0000, 0x0038, 0x0040, 0x0040, 0x0040, 0x0080, 0x0040, 0x0040, 0x0040, 0x0038, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1AA
//         
//  XX XXX 
// X  XX   
// X   X   
// X   X   
// X   XX  
// X   X   
// X   X   
// X  XX   
//  XX XXX 
//         
//         
//         
//         
//         
//         
0x0000, 0x006E, 0x0098, 0x0088, 0x0088, 0x008C, 0x0088, 0x0088, 0x0098, 0x006E, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1AB
//         
//         
//   XXX   
//  X   X  
//  X   X  
//  X   X  
//   XXX   
//         
// XXXXXXX 
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0038, 0x0044, 0x0044, 0x0044, 0x0038, 0x0000, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1AC
//         
// XXX     
//  X      
//  XXXXX  
//  X    X 
//  X    X 
//  X    X 
//  XXXXX  
//  X      
// XXX     
//         
//         
//         
//         
//         
//         
0x0000, 0x00E0, 0x0040, 0x007C, 0x0042, 0x0042, 0x0042, 0x007C, 0x0040, 0x00E0, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1AD
//         
// XXXXXXX 
//    X    
//    X    
//    X    
//    X    
//  XXXXX  
//    X    
//    X    
//    X    
//         
//         
//         
//         
//         
//         
0x0000, 0x00FE, 0x0010, 0x0010, 0x0010, 0x0010, 0x007C, 0x0010, 0x0010, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1AE
//         
//         
// X XXX   
// XX   X  
// X     X 
// X     X 
// X     X 
// X     X 
// X     X 
// X     X 
//       X 
//      X  
//    XX   
//         
//         
//         
0x0000, 0x0000, 0x00B8, 0x00C4, 0x0082, 0x0082, 0x0082, 0x0082, 0x0082, 0x0082, 0x0002, 0x0004, 0x0018, 0x0000, 0x0000, 0x0000, 
// Character 0x1AF
// XX      
// XX      
//  X      
//         
//  X XXX  
//  XX   X 
//  X    X 
//  X    X 
//  X    X 
//  X    X 
//         
//         
//         
//         
//         
//         
0x00C0, 0x00C0, 0x0040, 0x0000, 0x005C, 0x0062, 0x0042, 0x0042, 0x0042, 0x0042, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1B0
//         
//         
//         
//         
// X  X    
// X X     
// XX      
// X X     
// X  X    
// X   X   
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0090, 0x00A0, 0x00C0, 0x00A0, 0x0090, 0x0088, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1B1
//         
//    XXXX 
//       X 
//       X 
//       X 
//       X 
//       X 
//       X 
//       X 
//    XXXX 
//         
//         
//         
//         
//         
//         
0x0000, 0x001E, 0x0002, 0x0002, 0x0002, 0x0002, 0x0002, 0x0002, 0x0002, 0x001E, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1B2
//         
//      X  
//   XXXXX 
//      X  
//      X  
//   XX X  
//  X  XX  
// X    X  
//  X  XX  
//   XX X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0004, 0x003E, 0x0004, 0x0004, 0x0034, 0x004C, 0x0084, 0x004C, 0x0034, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1B3
//         
//  X X    
//   X     
//  X X    
//    XX   
//   X  X  
//  X   X  
//  X   X  
//  X   X  
//   XXX   
//         
//         
//         
//         
//         
//         
0x0000, 0x0050, 0x0020, 0x0050, 0x0018, 0x0024, 0x0044, 0x0044, 0x0044, 0x0038, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1B4
//         
//  X      
// XXXXX   
//  X      
//  X      
//  X XX   
//  XX  X  
//  X    X 
//  X    X 
//  X    X 
//         
//         
//         
//         
//         
//         
0x0000, 0x0040, 0x00F8, 0x0040, 0x0040, 0x0058, 0x0064, 0x0042, 0x0042, 0x0042, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1B5
//         
//         
//         
//         
//   XX    
//    X    
//    X    
//    X    
//    X    
//   XXX   
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0030, 0x0010, 0x0010, 0x0010, 0x0010, 0x0038, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1B6
//         
//  X   X  
//         
//         
// XX  XX  
//  X   X  
//  X   X  
//  X   X  
//  X   X  
// XXX  X  
//      X  
//      X  
//   X  X  
//    XX   
//         
//         
0x0000, 0x0044, 0x0000, 0x0000, 0x00CC, 0x0044, 0x0044, 0x0044, 0x0044, 0x00E4, 0x0004, 0x0004, 0x0024, 0x0018, 0x0000, 0x0000, 
// Character 0x1B7
//         
//  XX     
//   X     
//   X     
//   X  XX 
//   X  XX 
//   X     
//   X     
//   X     
//  XXX    
//         
//         
//         
//         
//         
//         
0x0000, 0x0060, 0x0020, 0x0020, 0x0026, 0x0026, 0x0020, 0x0020, 0x0020, 0x0070, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1B8
//         
//  XX     
//   X X   
//   XX    
//   X     
//  XX     
// X X     
//   X     
//   X     
//  XXX    
//         
//         
//         
//         
//         
//         
0x0000, 0x0060, 0x0028, 0x0030, 0x0020, 0x0060, 0x00A0, 0x0020, 0x0020, 0x0070, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1B9
//         
//   XXX   
//      X  
//      X  
//      X  
//       X 
//      X  
//      X  
//      X  
//   XXX   
//         
//         
//         
//         
//         
//         
0x0000, 0x0038, 0x0004, 0x0004, 0x0004, 0x0002, 0x0004, 0x0004, 0x0004, 0x0038, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1BA
//         
//         
//         
//         
//  XX XX  
// X  X  X 
// X  XXXX 
// X  X    
// X  X  X 
//  XX XX  
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x006C, 0x0092, 0x009E, 0x0090, 0x0092, 0x006C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1BB
//         
//  XXX    
// X   X   
// X   X   
// XXXX    
// X   X   
// X    X  
// X    X  
// XX   X  
// X XXX   
//         
//         
//         
//         
//         
//         
0x0000, 0x0070, 0x0088, 0x0088, 0x00F0, 0x0088, 0x0084, 0x0084, 0x00C4, 0x00B8, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1BC
//         
// XX      
//  X      
//  X      
//  X XXX  
//  XX   X 
//  X    X 
//  X    X 
//  XX   X 
//  X XXX  
//  X      
//  X      
//  X      
//         
//         
//         
0x0000, 0x00C0, 0x0040, 0x0040, 0x005C, 0x0062, 0x0042, 0x0042, 0x0062, 0x005C, 0x0040, 0x0040, 0x0040, 0x0000, 0x0000, 0x0000, 
// Character 0x1BD
//         
//   X     
//   X     
// XXXXX   
//   X     
//   X     
// XXXXX   
//   X     
//   X   X 
//    XXX  
//         
//         
//         
//         
//         
//         
0x0000, 0x0020, 0x0020, 0x00F8, 0x0020, 0x0020, 0x00F8, 0x0020, 0x0022, 0x001C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1BE
//         
//         
//         
//         
// X XXX   
// XX   X  
// X     X 
// X     X 
// X     X 
// X     X 
//       X 
//      X  
//    XX   
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x00B8, 0x00C4, 0x0082, 0x0082, 0x0082, 0x0082, 0x0002, 0x0004, 0x0018, 0x0000, 0x0000, 0x0000, 
// Character 0x1BF
//         
// XXXXXXX 
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1C0
//         
//    X    
//   X     
//   XX    
//   XX    
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0010, 0x0020, 0x0030, 0x0030, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1C1
//         
//    X    
//     X   
//    XX   
//    XX   
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0010, 0x0008, 0x0018, 0x0018, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1C2
//         
//         
//   XXX   
//  X   X  
// X     X 
// X     X 
// X     X 
//  X   X  
//   XXX   
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0038, 0x0044, 0x0082, 0x0082, 0x0082, 0x0044, 0x0038, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1C3
//         
//         
//         
//    XX   
//   XX    
//  X      
//         
//         
//         
// XXXXXX  
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0018, 0x0030, 0x0040, 0x0000, 0x0000, 0x0000, 0x00FC, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1C4
//         
//    XX   
//   XX    
//  X      
//         
//         
//         
// XXXXXX  
//         
// XXXXXX  
//         
//         
//         
//         
//         
//         
0x0000, 0x0018, 0x0030, 0x0040, 0x0000, 0x0000, 0x0000, 0x00FC, 0x0000, 0x00FC, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1C5
//         
//         
//         
//   XX    
//    XX   
//      X  
//         
//         
//         
// XXXXXX  
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0030, 0x0018, 0x0004, 0x0000, 0x0000, 0x0000, 0x00FC, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1C6
//         
//   XX    
//    XX   
//      X  
//         
//         
//         
// XXXXXX  
//         
// XXXXXX  
//         
//         
//         
//         
//         
//         
0x0000, 0x0030, 0x0018, 0x0004, 0x0000, 0x0000, 0x0000, 0x00FC, 0x0000, 0x00FC, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1C7
//         
//         
//         
//   X     
//  X X    
// X   X   
//         
//         
//         
// XXXXXX  
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0020, 0x0050, 0x0088, 0x0000, 0x0000, 0x0000, 0x00FC, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1C8
//         
//   X     
//  X X    
// X   X   
//         
//         
//         
// XXXXXX  
//         
// XXXXXX  
//         
//         
//         
//         
//         
//         
0x0000, 0x0020, 0x0050, 0x0088, 0x0000, 0x0000, 0x0000, 0x00FC, 0x0000, 0x00FC, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1C9
//         
//         
//         
// X   X   
//  X X    
//   X     
//         
//         
//         
// XXXXXX  
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0088, 0x0050, 0x0020, 0x0000, 0x0000, 0x0000, 0x00FC, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1CA
//         
// X   X   
//  X X    
//   X     
//         
//         
//         
// XXXXXX  
//         
// XXXXXX  
//         
//         
//         
//         
//         
//         
0x0000, 0x0088, 0x0050, 0x0020, 0x0000, 0x0000, 0x0000, 0x00FC, 0x0000, 0x00FC, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1CB
//         
//         
//         
// X   X   
// X   X   
//  XXX    
//         
//         
//         
// XXXXXX  
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0088, 0x0088, 0x0070, 0x0000, 0x0000, 0x0000, 0x00FC, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1CC
//         
// X   X   
// X   X   
//  XXX    
//         
//         
//         
// XXXXXX  
//         
// XXXXXX  
//         
//         
//         
//         
//         
//         
0x0000, 0x0088, 0x0088, 0x0070, 0x0000, 0x0000, 0x0000, 0x00FC, 0x0000, 0x00FC, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1CD
//         
//         
//         
// XX  XX  
// XX  XX  
//         
//         
//         
//         
// XXXXXX  
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x00CC, 0x00CC, 0x0000, 0x0000, 0x0000, 0x0000, 0x00FC, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1CE
//         
// XX  XX  
// XX  XX  
//         
//         
//         
//         
// XXXXXX  
//         
// XXXXXX  
//         
//         
//         
//         
//         
//         
0x0000, 0x00CC, 0x00CC, 0x0000, 0x0000, 0x0000, 0x0000, 0x00FC, 0x0000, 0x00FC, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1CF
//         
//         
//         
//   XX    
//  X  X   
//  X  X   
//   XX    
//         
//         
// XXXXXX  
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0030, 0x0048, 0x0048, 0x0030, 0x0000, 0x0000, 0x00FC, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1D0
//         
//   XX    
//  X  X   
//  X  X   
//   XX    
//         
//         
// XXXXXX  
//         
// XXXXXX  
//         
//         
//         
//         
//         
//         
0x0000, 0x0030, 0x0048, 0x0048, 0x0030, 0x0000, 0x0000, 0x00FC, 0x0000, 0x00FC, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1D1
//         
//         
//         
//  X      
// X X X   
//    X    
//         
//         
//         
// XXXXXX  
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0040, 0x00A8, 0x0010, 0x0000, 0x0000, 0x0000, 0x00FC, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1D2
//         
//  X      
// X X X   
//    X    
//         
//         
//         
// XXXXXX  
//         
// XXXXXX  
//         
//         
//         
//         
//         
//         
0x0000, 0x0040, 0x00A8, 0x0010, 0x0000, 0x0000, 0x0000, 0x00FC, 0x0000, 0x00FC, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1D3
//         
//         
//         
//   XX    
//   XX    
//         
//         
//         
//         
// XXXXXX  
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0030, 0x0030, 0x0000, 0x0000, 0x0000, 0x0000, 0x00FC, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1D4
//         
//   XX    
//   XX    
//         
//         
//         
//         
// XXXXXX  
//         
// XXXXXX  
//         
//         
//         
//         
//         
//         
0x0000, 0x0030, 0x0030, 0x0000, 0x0000, 0x0000, 0x0000, 0x00FC, 0x0000, 0x00FC, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1D5
//         
//         
//         
//  XXX    
// X   X   
// X   X   
//         
//         
//         
// XXXXXX  
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0070, 0x0088, 0x0088, 0x0000, 0x0000, 0x0000, 0x00FC, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1D6
//         
//  XXX    
// X   X   
// X   X   
//         
//         
//         
// XXXXXX  
//         
// XXXXXX  
//         
//         
//         
//         
//         
//         
0x0000, 0x0070, 0x0088, 0x0088, 0x0000, 0x0000, 0x0000, 0x00FC, 0x0000, 0x00FC, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1D7
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1D8
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1D9
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1DA
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1DB
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1DC
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1DD
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1DE
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1DF
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1E0
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1E1
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1E2
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1E3
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1E4
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1E5
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1E6
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1E7
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1E8
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1E9
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1EA
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1EB
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1EC
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1ED
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1EE
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1EF
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1F0
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1F1
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1F2
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1F3
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1F4
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1F5
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1F6
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1F7
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1F8
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1F9
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1FA
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1FB
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1FC
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1FD
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1FE
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x1FF
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x200
//         
//      X  
//     X   
//    X    
//   X     
//  X      
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0004, 0x0008, 0x0010, 0x0020, 0x0040, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x201
//         
//     X   
//    X    
//    X    
//    X    
//     X   
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0008, 0x0010, 0x0010, 0x0010, 0x0008, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x202
//         
//    X    
//     X   
//     X   
//     X   
//    X    
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0010, 0x0008, 0x0008, 0x0008, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x203
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x204
//         
//   XXXX  
//    X  X 
//    X  X 
//    X  X 
//   XXXX  
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x003C, 0x0012, 0x0012, 0x0012, 0x003C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x205
//         
//   XXXX  
//   X     
//   XXX   
//   X     
//   XXXX  
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x003C, 0x0020, 0x0038, 0x0020, 0x003C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x206
//         
//   XXXX  
//   X     
//   XXX   
//   X     
//   X     
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x003C, 0x0020, 0x0038, 0x0020, 0x0020, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x207
//         
//    XXX  
//   X     
//   X XX  
//   X  X  
//    XX   
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x001C, 0x0020, 0x002C, 0x0024, 0x0018, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x208
//         
//   X   X 
//   X   X 
//   XXXXX 
//   X   X 
//   X   X 
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0022, 0x0022, 0x003E, 0x0022, 0x0022, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x209
//         
//    XXX  
//     X   
//     X   
//     X   
//    XXX  
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x001C, 0x0008, 0x0008, 0x0008, 0x001C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x20A
//         
//    XXX  
//      X  
//      X  
//    X X  
//     X   
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x001C, 0x0004, 0x0004, 0x0014, 0x0008, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x20B
//         
//   X  X  
//   X X   
//   XX    
//   X X   
//   X  X  
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0024, 0x0028, 0x0030, 0x0028, 0x0024, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x20C
//         
//   X     
//   X     
//   X     
//   X     
//   XXXX  
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0020, 0x0020, 0x0020, 0x0020, 0x003C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x20D
//         
//   X   X 
//   XX XX 
//   X X X 
//   X   X 
//   X   X 
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0022, 0x0036, 0x002A, 0x0022, 0x0022, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x20E
//         
//   X   X 
//   XX  X 
//   X X X 
//   X  XX 
//   X   X 
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0022, 0x0032, 0x002A, 0x0026, 0x0022, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x20F
//         
//    XXX  
//   X   X 
//   X   X 
//   X   X 
//    XXX  
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x001C, 0x0022, 0x0022, 0x0022, 0x001C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x210
//         
//   XXXX  
//   X   X 
//   XXXX  
//   X     
//   X     
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x003C, 0x0022, 0x003C, 0x0020, 0x0020, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x211
//         
//    XXX  
//   X   X 
//   X   X 
//   X  XX 
//    XXXX 
//        X
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x001C, 0x0022, 0x0022, 0x0026, 0x001E, 0x0001, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x212
//         
//   XXX   
//   X  X  
//   XXXX  
//   X X   
//   X  X  
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0038, 0x0024, 0x003C, 0x0028, 0x0024, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x213
//         
//    XXX  
//   X     
//    XX   
//      X  
//   XXX   
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x001C, 0x0020, 0x0018, 0x0004, 0x0038, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x214
//         
//   XXXXX 
//     X   
//     X   
//     X   
//     X   
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x003E, 0x0008, 0x0008, 0x0008, 0x0008, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x215
//         
//   X   X 
//   X   X 
//   X   X 
//   X   X 
//    XXX  
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0022, 0x0022, 0x0022, 0x0022, 0x001C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x216
//         
//   X   X 
//   X   X 
//    X X  
//    X X  
//     X   
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0022, 0x0022, 0x0014, 0x0014, 0x0008, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x217
//         
//   X   X 
//   X X X 
//   X X X 
//   X X X 
//    XXX  
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0022, 0x002A, 0x002A, 0x002A, 0x001C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x218
//         
//   X   X 
//    X X  
//     X   
//    X X  
//   X   X 
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0022, 0x0014, 0x0008, 0x0014, 0x0022, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x219
//         
//   X   X 
//   X   X 
//    X X  
//     X   
//     X   
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0022, 0x0022, 0x0014, 0x0008, 0x0008, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x21A
//         
//   XXXXX 
//      X  
//     X   
//    X    
//   XXXXX 
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x003E, 0x0004, 0x0008, 0x0010, 0x003E, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x21B
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x21C
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x21D
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x21E
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x21F
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x220
//         
//         
//         
//         
//         
//         
//         
//      X  
//     X   
//    X    
//   X     
//  X      
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0004, 0x0008, 0x0010, 0x0020, 0x0040, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x221
//         
//         
//         
//         
//         
//         
//         
//     X   
//    X    
//    X    
//    X    
//     X   
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0008, 0x0010, 0x0010, 0x0010, 0x0008, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x222
//         
//         
//         
//         
//         
//         
//         
//    X    
//     X   
//     X   
//     X   
//    X    
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0010, 0x0008, 0x0008, 0x0008, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x223
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x224
//         
//         
//         
//         
//         
//         
//         
//   XXXX  
//    X  X 
//    X  X 
//    X  X 
//   XXXX  
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x003C, 0x0012, 0x0012, 0x0012, 0x003C, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x225
//         
//         
//         
//         
//         
//         
//         
//   XXXX  
//   X     
//   XXX   
//   X     
//   XXXX  
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x003C, 0x0020, 0x0038, 0x0020, 0x003C, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x226
//         
//         
//         
//         
//         
//         
//         
//   XXXX  
//   X     
//   XXX   
//   X     
//   X     
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x003C, 0x0020, 0x0038, 0x0020, 0x0020, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x227
//         
//         
//         
//         
//         
//         
//         
//    XXX  
//   X     
//   X XX  
//   X  X  
//    XX   
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x001C, 0x0020, 0x002C, 0x0024, 0x0018, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x228
//         
//         
//         
//         
//         
//         
//         
//   X   X 
//   X   X 
//   XXXXX 
//   X   X 
//   X   X 
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0022, 0x0022, 0x003E, 0x0022, 0x0022, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x229
//         
//         
//         
//         
//         
//         
//         
//    XXX  
//     X   
//     X   
//     X   
//    XXX  
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x001C, 0x0008, 0x0008, 0x0008, 0x001C, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x22A
//         
//         
//         
//         
//         
//         
//         
//    XXX  
//      X  
//      X  
//    X X  
//     X   
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x001C, 0x0004, 0x0004, 0x0014, 0x0008, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x22B
//         
//         
//         
//         
//         
//         
//         
//   X  X  
//   X X   
//   XX    
//   X X   
//   X  X  
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0024, 0x0028, 0x0030, 0x0028, 0x0024, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x22C
//         
//         
//         
//         
//         
//         
//         
//   X     
//   X     
//   X     
//   X     
//   XXXX  
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0020, 0x0020, 0x0020, 0x0020, 0x003C, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x22D
//         
//         
//         
//         
//         
//         
//         
//   X   X 
//   XX XX 
//   X X X 
//   X   X 
//   X   X 
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0022, 0x0036, 0x002A, 0x0022, 0x0022, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x22E
//         
//         
//         
//         
//         
//         
//         
//   X   X 
//   XX  X 
//   X X X 
//   X  XX 
//   X   X 
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0022, 0x0032, 0x002A, 0x0026, 0x0022, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x22F
//         
//         
//         
//         
//         
//         
//         
//    XXX  
//   X   X 
//   X   X 
//   X   X 
//    XXX  
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x001C, 0x0022, 0x0022, 0x0022, 0x001C, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x230
//         
//         
//         
//         
//         
//         
//         
//   XXXX  
//   X   X 
//   XXXX  
//   X     
//   X     
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x003C, 0x0022, 0x003C, 0x0020, 0x0020, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x231
//         
//         
//         
//         
//         
//         
//         
//    XXX  
//   X   X 
//   X   X 
//   X  XX 
//    XXXX 
//        X
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x001C, 0x0022, 0x0022, 0x0026, 0x001E, 0x0001, 0x0000, 0x0000, 0x0000, 
// Character 0x232
//         
//         
//         
//         
//         
//         
//         
//   XXX   
//   X  X  
//   XXXX  
//   X X   
//   X  X  
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0038, 0x0024, 0x003C, 0x0028, 0x0024, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x233
//         
//         
//         
//         
//         
//         
//         
//    XXX  
//   X     
//    XX   
//      X  
//   XXX   
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x001C, 0x0020, 0x0018, 0x0004, 0x0038, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x234
//         
//         
//         
//         
//         
//         
//         
//   XXXXX 
//     X   
//     X   
//     X   
//     X   
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x003E, 0x0008, 0x0008, 0x0008, 0x0008, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x235
//         
//         
//         
//         
//         
//         
//         
//   X   X 
//   X   X 
//   X   X 
//   X   X 
//    XXX  
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0022, 0x0022, 0x0022, 0x0022, 0x001C, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x236
//         
//         
//         
//         
//         
//         
//         
//   X   X 
//   X   X 
//    X X  
//    X X  
//     X   
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0022, 0x0022, 0x0014, 0x0014, 0x0008, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x237
//         
//         
//         
//         
//         
//         
//         
//   X   X 
//   X X X 
//   X X X 
//   X X X 
//    XXX  
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0022, 0x002A, 0x002A, 0x002A, 0x001C, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x238
//         
//         
//         
//         
//         
//         
//         
//   X   X 
//    X X  
//     X   
//    X X  
//   X   X 
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0022, 0x0014, 0x0008, 0x0014, 0x0022, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x239
//         
//         
//         
//         
//         
//         
//         
//   X   X 
//   X   X 
//    X X  
//     X   
//     X   
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0022, 0x0022, 0x0014, 0x0008, 0x0008, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x23A
//         
//         
//         
//         
//         
//         
//         
//   XXXXX 
//      X  
//     X   
//    X    
//   XXXXX 
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x003E, 0x0004, 0x0008, 0x0010, 0x003E, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x23B
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x23C
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x23D
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x23E
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x23F
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x240
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x241
//         
//    XX   
//      X  
//    XXX  
//   X  X  
//    XXXX 
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0018, 0x0004, 0x001C, 0x0024, 0x001E, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x242
//         
//   X     
//   X     
//   XXX   
//   X  X  
//   XXX   
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0020, 0x0020, 0x0038, 0x0024, 0x0038, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x243
//         
//         
//    XX   
//   X     
//   X     
//    XX   
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0018, 0x0020, 0x0020, 0x0018, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x244
//         
//      X  
//      X  
//    XXX  
//   X  X  
//    XXX  
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0004, 0x0004, 0x001C, 0x0024, 0x001C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x245
//         
//    XXX  
//   X   X 
//   XXXX  
//   X     
//    XXX  
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x001C, 0x0022, 0x003C, 0x0020, 0x001C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x246
//         
//     X   
//    X X  
//    X    
//   XXX   
//    X    
//    X    
//    X    
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0008, 0x0014, 0x0010, 0x0038, 0x0010, 0x0010, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x247
//         
//         
//    XX   
//   X  X  
//   X  X  
//    XXX  
//      X  
//   XXX   
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0018, 0x0024, 0x0024, 0x001C, 0x0004, 0x0038, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x248
//         
//   X     
//   X     
//   XXX   
//   X  X  
//   X  X  
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0020, 0x0020, 0x0038, 0x0024, 0x0024, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x249
//         
//    X    
//         
//   XX    
//    X    
//   XXX   
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0010, 0x0000, 0x0030, 0x0010, 0x0038, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x24A
//         
//     X   
//         
//    XX   
//     X   
//     X   
//   X X   
//    X    
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0008, 0x0000, 0x0018, 0x0008, 0x0008, 0x0028, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x24B
//         
//   X     
//   X X   
//   XX    
//   XX    
//   X X   
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0020, 0x0028, 0x0030, 0x0030, 0x0028, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x24C
//         
//   XX    
//    X    
//    X    
//    X    
//   XXX   
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0030, 0x0010, 0x0010, 0x0010, 0x0038, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x24D
//         
//         
//   XXXX  
//   X X X 
//   X X X 
//   X X X 
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x003C, 0x002A, 0x002A, 0x002A, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x24E
//         
//         
//   X XX  
//    X  X 
//    X  X 
//    X  X 
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x002C, 0x0012, 0x0012, 0x0012, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x24F
//         
//         
//    XX   
//   X  X  
//   X  X  
//    XX   
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0018, 0x0024, 0x0024, 0x0018, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x250
//         
//         
//    XX   
//   X  X  
//   X  X  
//   XXX   
//   X     
//   X     
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0018, 0x0024, 0x0024, 0x0038, 0x0020, 0x0020, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x251
//         
//         
//    XX   
//   X  X  
//   X  X  
//    XXX  
//     XXX 
//      X  
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0018, 0x0024, 0x0024, 0x001C, 0x000E, 0x0004, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x252
//         
//         
//   X XX  
//    X  X 
//    X    
//    X    
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x002C, 0x0012, 0x0010, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x253
//         
//         
//     XX  
//    X    
//     X   
//   XX    
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x000C, 0x0010, 0x0008, 0x0030, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x254
//         
//    X    
//   XXX   
//    X    
//    X X  
//     X   
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0010, 0x0038, 0x0010, 0x0014, 0x0008, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x255
//         
//         
//   X  X  
//   X  X  
//   X  X  
//    XX   
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0024, 0x0024, 0x0024, 0x0018, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x256
//         
//         
//   X   X 
//   X   X 
//    X X  
//     X   
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0022, 0x0022, 0x0014, 0x0008, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x257
//         
//         
//   X X X 
//   X X X 
//   X X X 
//    X X  
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x002A, 0x002A, 0x002A, 0x0014, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x258
//         
//         
//   X  X  
//    XX   
//    XX   
//   X  X  
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0024, 0x0018, 0x0018, 0x0024, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x259
//         
//         
//   X  X  
//   X  X  
//   X  X  
//    XXX  
//      X  
//    XX   
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0024, 0x0024, 0x0024, 0x001C, 0x0004, 0x0018, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x25A
//         
//         
//   XXXX  
//     X   
//    X    
//   XXXX  
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x003C, 0x0008, 0x0010, 0x003C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x25B
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x25C
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x25D
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x25E
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x25F
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x260
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x261
//         
//         
//         
//         
//         
//         
//         
//    XX   
//      X  
//    XXX  
//   X  X  
//    XXXX 
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0018, 0x0004, 0x001C, 0x0024, 0x001E, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x262
//         
//         
//         
//         
//         
//         
//         
//   X     
//   X     
//   XXX   
//   X  X  
//   XXX   
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0020, 0x0020, 0x0038, 0x0024, 0x0038, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x263
//         
//         
//         
//         
//         
//         
//         
//         
//    XX   
//   X     
//   X     
//    XX   
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0018, 0x0020, 0x0020, 0x0018, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x264
//         
//         
//         
//         
//         
//         
//         
//      X  
//      X  
//    XXX  
//   X  X  
//    XXX  
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0004, 0x0004, 0x001C, 0x0024, 0x001C, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x265
//         
//         
//         
//         
//         
//         
//         
//    XXX  
//   X   X 
//   XXXX  
//   X     
//    XXX  
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x001C, 0x0022, 0x003C, 0x0020, 0x001C, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x266
//         
//         
//         
//         
//         
//         
//         
//     X   
//    X X  
//    X    
//   XXX   
//    X    
//    X    
//    X    
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0008, 0x0014, 0x0010, 0x0038, 0x0010, 0x0010, 0x0010, 0x0000, 0x0000, 
// Character 0x267
//         
//         
//         
//         
//         
//         
//         
//         
//    XX   
//   X  X  
//   X  X  
//    XXX  
//      X  
//   XXX   
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0018, 0x0024, 0x0024, 0x001C, 0x0004, 0x0038, 0x0000, 0x0000, 
// Character 0x268
//         
//         
//         
//         
//         
//         
//         
//   X     
//   X     
//   XXX   
//   X  X  
//   X  X  
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0020, 0x0020, 0x0038, 0x0024, 0x0024, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x269
//         
//         
//         
//         
//         
//         
//         
//    X    
//         
//   XX    
//    X    
//   XXX   
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0010, 0x0000, 0x0030, 0x0010, 0x0038, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x26A
//         
//         
//         
//         
//         
//         
//         
//     X   
//         
//     X   
//     X   
//     X   
//   X X   
//    X    
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0008, 0x0000, 0x0008, 0x0008, 0x0008, 0x0028, 0x0010, 0x0000, 0x0000, 
// Character 0x26B
//         
//         
//         
//         
//         
//         
//         
//   X     
//   X X   
//   XX    
//   XX    
//   X X   
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0020, 0x0028, 0x0030, 0x0030, 0x0028, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x26C
//         
//         
//         
//         
//         
//         
//         
//   XX    
//    X    
//    X    
//    X    
//   XXX   
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0030, 0x0010, 0x0010, 0x0010, 0x0038, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x26D
//         
//         
//         
//         
//         
//         
//         
//         
//   XXXX  
//   X X X 
//   X X X 
//   X X X 
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x003C, 0x002A, 0x002A, 0x002A, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x26E
//         
//         
//         
//         
//         
//         
//         
//         
//   X XX  
//    X  X 
//    X  X 
//    X  X 
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x002C, 0x0012, 0x0012, 0x0012, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x26F
//         
//         
//         
//         
//         
//         
//         
//         
//    XX   
//   X  X  
//   X  X  
//    XX   
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0018, 0x0024, 0x0024, 0x0018, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x270
//         
//         
//         
//         
//         
//         
//         
//         
//    XX   
//   X  X  
//   X  X  
//   XXX   
//   X     
//   X     
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0018, 0x0024, 0x0024, 0x0038, 0x0020, 0x0020, 0x0000, 0x0000, 
// Character 0x271
//         
//         
//         
//         
//         
//         
//         
//         
//    XX   
//   X  X  
//   X  X  
//    XXX  
//     XXX 
//      X  
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0018, 0x0024, 0x0024, 0x001C, 0x000E, 0x0004, 0x0000, 0x0000, 
// Character 0x272
//         
//         
//         
//         
//         
//         
//         
//         
//   X XX  
//    X  X 
//    X    
//    X    
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x002C, 0x0012, 0x0010, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x273
//         
//         
//         
//         
//         
//         
//         
//         
//     XX  
//    X    
//     X   
//   XX    
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x000C, 0x0010, 0x0008, 0x0030, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x274
//         
//         
//         
//         
//         
//         
//         
//    X    
//   XXX   
//    X    
//    X X  
//     X   
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0010, 0x0038, 0x0010, 0x0014, 0x0008, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x275
//         
//         
//         
//         
//         
//         
//         
//         
//   X  X  
//   X  X  
//   X  X  
//    XX   
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0024, 0x0024, 0x0024, 0x0018, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x276
//         
//         
//         
//         
//         
//         
//         
//         
//   X   X 
//   X   X 
//    X X  
//     X   
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0022, 0x0022, 0x0014, 0x0008, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x277
//         
//         
//         
//         
//         
//         
//         
//         
//   X X X 
//   X X X 
//   X X X 
//    X X  
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x002A, 0x002A, 0x002A, 0x0014, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x278
//         
//         
//         
//         
//         
//         
//         
//         
//   X  X  
//    XX   
//    XX   
//   X  X  
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0024, 0x0018, 0x0018, 0x0024, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x279
//         
//         
//         
//         
//         
//         
//         
//         
//   X  X  
//   X  X  
//   X  X  
//    XXX  
//      X  
//    XX   
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0024, 0x0024, 0x0024, 0x001C, 0x0004, 0x0018, 0x0000, 0x0000, 
// Character 0x27A
//         
//         
//         
//         
//         
//         
//         
//         
//   XXXX  
//     X   
//    X    
//   XXXX  
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x003C, 0x0008, 0x0010, 0x003C, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x27B
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x27C
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x27D
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x27E
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x27F
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x280
//         
//         
//         
//         
//         
//         
//         
//     X   
//    XX   
//   X X   
//   X X   
//  X  X   
//  X  X   
// X   X   
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0008, 0x0018, 0x0028, 0x0028, 0x0048, 0x0048, 0x0088, 0x0000, 0x0000, 
// Character 0x281
//         
//         
//         
//         
//         
//         
//         
//     X   
//     X   
//    X X  
//   X   X 
//  X     X
//  X     X
// X      X
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0008, 0x0008, 0x0014, 0x0022, 0x0041, 0x0041, 0x0081, 0x0000, 0x0000, 
// Character 0x282
//         
//         
//         
//         
//         
//         
//         
//     XXXX
//    X    
//   X     
//   X     
//  X      
//  X      
// X       
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x000F, 0x0010, 0x0020, 0x0020, 0x0040, 0x0040, 0x0080, 0x0000, 0x0000, 
// Character 0x283
//        X
//       X 
//       X 
//      X  
//      X  
//     X   
//     X   
//    X    
//    X    
//   X     
//   X     
//  X      
//  X      
// X       
//         
//         
0x0001, 0x0002, 0x0002, 0x0004, 0x0004, 0x0008, 0x0008, 0x0010, 0x0010, 0x0020, 0x0020, 0x0040, 0x0040, 0x0080, 0x0000, 0x0000, 
// Character 0x284
//     X   
//     X   
//     X   
//     X   
//     X   
//     X   
//     X   
//     X   
//    X    
//    X    
//   X     
//   X     
//  X      
// X       
//         
//         
0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0010, 0x0010, 0x0020, 0x0020, 0x0040, 0x0080, 0x0000, 0x0000, 
// Character 0x285
// X       
//  X      
//   X     
//   X     
//    X    
//    X    
//     X   
//     X   
//    X    
//    X    
//   X     
//   X     
//  X      
// X       
//         
//         
0x0080, 0x0040, 0x0020, 0x0020, 0x0010, 0x0010, 0x0008, 0x0008, 0x0010, 0x0010, 0x0020, 0x0020, 0x0040, 0x0080, 0x0000, 0x0000, 
// Character 0x286
//         
//         
//         
//         
//         
//         
//         
// XXXXX   
//     X   
//     X   
//    X    
//   X     
//  X      
// X       
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x00F8, 0x0008, 0x0008, 0x0010, 0x0020, 0x0040, 0x0080, 0x0000, 0x0000, 
// Character 0x287
//         
//         
//         
//         
//         
//         
//         
//     X   
//     XX  
//     X X 
//     X X 
//     X X 
//     X X 
//     X  X
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0008, 0x000C, 0x000A, 0x000A, 0x000A, 0x000A, 0x0009, 0x0000, 0x0000, 
// Character 0x288
//         
//         
//         
//         
//         
//         
//         
//     XXXX
//     X   
//      X  
//      X  
//      X  
//       X 
//        X
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x000F, 0x0008, 0x0004, 0x0004, 0x0004, 0x0002, 0x0001, 0x0000, 0x0000, 
// Character 0x289
//        X
//       X 
//       X 
//       X 
//      X  
//      X  
//      X  
//     X   
//      X  
//      X  
//      X  
//       X 
//       X 
//        X
//         
//         
0x0001, 0x0002, 0x0002, 0x0002, 0x0004, 0x0004, 0x0004, 0x0008, 0x0004, 0x0004, 0x0004, 0x0002, 0x0002, 0x0001, 0x0000, 0x0000, 
// Character 0x28A
//     X   
//     X   
//     X   
//     X   
//     X   
//     X   
//     X   
//     X   
//      X  
//      X  
//      X  
//       X 
//       X 
//        X
//         
//         
0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0004, 0x0004, 0x0004, 0x0002, 0x0002, 0x0001, 0x0000, 0x0000, 
// Character 0x28B
// X       
//  X      
//  X      
//   X     
//   X     
//    X    
//    X    
//     X   
//     X   
//      X  
//      X  
//       X 
//       X 
//        X
//         
//         
0x0080, 0x0040, 0x0040, 0x0020, 0x0020, 0x0010, 0x0010, 0x0008, 0x0008, 0x0004, 0x0004, 0x0002, 0x0002, 0x0001, 0x0000, 0x0000, 
// Character 0x28C
//         
//         
//         
//         
//         
//         
//         
// XXXXX   
//      X  
//      X  
//       X 
//       X 
//       X 
//        X
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x00F8, 0x0004, 0x0004, 0x0002, 0x0002, 0x0002, 0x0001, 0x0000, 0x0000, 
// Character 0x28D
//        X
//       X 
//       X 
//       X 
//      X  
//      X  
//      X  
//     X   
//     X   
//     X   
//     X   
//     X   
//     X   
//     X   
//         
//         
0x0001, 0x0002, 0x0002, 0x0002, 0x0004, 0x0004, 0x0004, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0008, 0x0000, 0x0000, 
// Character 0x28E
//        X
//       X 
//       X 
//      X  
//      X  
//      X  
//     X   
//     XXXX
//         
//         
//         
//         
//         
//         
//         
//         
0x0001, 0x0002, 0x0002, 0x0004, 0x0004, 0x0004, 0x0008, 0x000F, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x28F
//     X  X
//     X X 
//     X X 
//     X X 
//     X X 
//     X X 
//     XX  
//     X   
//         
//         
//         
//         
//         
//         
//         
//         
0x0009, 0x000A, 0x000A, 0x000A, 0x000A, 0x000A, 0x000C, 0x0008, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x290
// X      X
//  X    X 
//  X    X 
//   X   X 
//   X   X 
//    X X  
//    X X  
//     X   
//         
//         
//         
//         
//         
//         
//         
//         
0x0081, 0x0042, 0x0042, 0x0022, 0x0022, 0x0014, 0x0014, 0x0008, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x291
//        X
//       X 
//       X 
//       X 
//       X 
//      X  
//      X  
// XXXXX   
//         
//         
//         
//         
//         
//         
//         
//         
0x0001, 0x0002, 0x0002, 0x0002, 0x0002, 0x0004, 0x0004, 0x00F8, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x292
// X       
//  X      
//  X      
//  X      
//   X     
//   X     
//   X     
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//         
//         
0x0080, 0x0040, 0x0040, 0x0040, 0x0020, 0x0020, 0x0020, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0000, 0x0000, 
// Character 0x293
// X       
//  X      
//  X      
//  X      
//   X     
//   X     
//   X     
//    XXXXX
//         
//         
//         
//         
//         
//         
//         
//         
0x0080, 0x0040, 0x0040, 0x0040, 0x0020, 0x0020, 0x0020, 0x001F, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x294
// X   X   
//  X  X   
//  X  X   
//  X  X   
//   X X   
//   X X   
//    XX   
//     X   
//         
//         
//         
//         
//         
//         
//         
//         
0x0088, 0x0048, 0x0048, 0x0048, 0x0028, 0x0028, 0x0018, 0x0008, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x295
// X       
//  X      
//   X     
//   X     
//    X    
//    X    
//     X   
// XXXXX   
//         
//         
//         
//         
//         
//         
//         
//         
0x0080, 0x0040, 0x0020, 0x0020, 0x0010, 0x0010, 0x0008, 0x00F8, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x296
//   XXXXXX
//    XXXXX
//      XXX
//     X  X
//     X   
//    X    
//    X    
//   X     
//   X     
//   X     
//  X      
//  X      
// X       
// X       
//         
//         
0x003F, 0x001F, 0x0007, 0x0009, 0x0008, 0x0010, 0x0010, 0x0020, 0x0020, 0x0020, 0x0040, 0x0040, 0x0080, 0x0080, 0x0000, 0x0000, 
// Character 0x297
//        X
//        X
//       X 
//       X 
//      X  
//      X  
//     X   
//     X   
//     X   
//    X    
// X  X    
// XXX     
// XXXXX   
// XXXXXX  
//         
//         
0x0001, 0x0001, 0x0002, 0x0002, 0x0004, 0x0004, 0x0008, 0x0008, 0x0008, 0x0010, 0x0090, 0x00E0, 0x00F8, 0x00FC, 0x0000, 0x0000, 
// Character 0x298
// X       
// X       
//  X      
//  X      
//   X     
//   X     
//    X    
//    X    
//    X    
//     X   
//     X  X
//      XXX
//    XXXXX
//   XXXXXX
//         
//         
0x0080, 0x0080, 0x0040, 0x0040, 0x0020, 0x0020, 0x0010, 0x0010, 0x0010, 0x0008, 0x0009, 0x0007, 0x001F, 0x003F, 0x0000, 0x0000, 
// Character 0x299
// XXXXXX  
// XXXXX   
// XXX     
// X  X    
//    X    
//     X   
//     X   
//      X  
//      X  
//      X  
//       X 
//       X 
//        X
//        X
//         
//         
0x00FC, 0x00F8, 0x00E0, 0x0090, 0x0010, 0x0008, 0x0008, 0x0004, 0x0004, 0x0004, 0x0002, 0x0002, 0x0001, 0x0001, 0x0000, 0x0000, 
// Character 0x29A
//         
//         
//         
//    X    
//    XX   
// XXXX X  
// X     X 
// XXXX X  
//    XX   
//    X    
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0010, 0x0018, 0x00F4, 0x0082, 0x00F4, 0x0018, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x29B
//         
//         
//         
//    X    
//   XX    
//  X XXXX 
// X     X 
//  X XXXX 
//   XX    
//    X    
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0010, 0x0030, 0x005E, 0x0082, 0x005E, 0x0030, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x29C
//         
//    X    
//   X X   
//  X   X  
// XXX XXX 
//   X X   
//   X X   
//   X X   
//   X X   
//   XXX   
//         
//         
//         
//         
//         
//         
0x0000, 0x0010, 0x0028, 0x0044, 0x00EE, 0x0028, 0x0028, 0x0028, 0x0028, 0x0038, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x29D
//         
//   XXX   
//   X X   
//   X X   
//   X X   
//   X X   
// XXX XXX 
//  X   X  
//   X X   
//    X    
//         
//         
//         
//         
//         
//         
0x0000, 0x0038, 0x0028, 0x0028, 0x0028, 0x0028, 0x00EE, 0x0044, 0x0028, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x29E
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x29F
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2A0
//         
//         
//         
//         
//         
//         
//         
//        X
//       XX
//      XXX
//       XX
//   XXXXXX
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0001, 0x0003, 0x0007, 0x0003, 0x003F, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2A1
//         
//         
//         
//         
//         
//         
//         
// XX      
// XXX     
// XXXX    
// XXX     
// XXXXXXX 
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x00C0, 0x00E0, 0x00F0, 0x00E0, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2A2
//         
//         
//   XXXX  
//   XXXX  
//   XXXX  
//   XXXX  
//   XXXXXX
//     XXXX
//     XXXX
//     XXXX
//   XXXXXX
//   XXXXXX
//         
//         
//         
//         
0x0000, 0x0000, 0x003C, 0x003C, 0x003C, 0x003C, 0x003F, 0x000F, 0x000F, 0x000F, 0x003F, 0x003F, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2A3
//         
//         
//    XXXX 
//    XXXX 
//    XXXX 
//    XXXX 
// XXXXXXX 
// XXXXX   
// XXXXX   
// XXXXX   
// XXXXXXX 
// XXXXXXX 
//         
//         
//         
//         
0x0000, 0x0000, 0x001E, 0x001E, 0x001E, 0x001E, 0x00FE, 0x00F8, 0x00F8, 0x00F8, 0x00FE, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2A4
//         
//         
//       XX
//      XXX
//     XXXX
//     XXXX
//      XXX
//       XX
//      XXX
//     XXXX
//    XXXXX
//   XXXXXX
//         
//         
//         
//         
0x0000, 0x0000, 0x0003, 0x0007, 0x000F, 0x000F, 0x0007, 0x0003, 0x0007, 0x000F, 0x001F, 0x003F, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2A5
//         
//         
// XXX     
// XXXX    
// XXXXXX  
// XXXXXXX 
// XX  XXX 
// XXX     
// XXXX    
// XXXXX   
// XXXXXX  
// XXXXXXX 
//         
//         
//         
//         
0x0000, 0x0000, 0x00E0, 0x00F0, 0x00FC, 0x00FE, 0x00CE, 0x00E0, 0x00F0, 0x00F8, 0x00FC, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2A6
//         
//      XXX
//     XXXX
//    XXXXX
//    XXXXX
//     XXXX
//      XXX
//       XX
//       XX
//       XX
//       XX
//   XXXXXX
//         
//         
//         
//         
0x0000, 0x0007, 0x000F, 0x001F, 0x001F, 0x000F, 0x0007, 0x0003, 0x0003, 0x0003, 0x0003, 0x003F, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2A7
//         
// XXXX    
// XXXXX   
// XXXXXX  
// XXXXXX  
// XXXXX   
// XXXX    
// XXX     
// XXX     
// XXX     
// XXX     
// XXXXXXX 
//         
//         
//         
//         
0x0000, 0x00F0, 0x00F8, 0x00FC, 0x00FC, 0x00F8, 0x00F0, 0x00E0, 0x00E0, 0x00E0, 0x00E0, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2A8
//        X
//    XX  X
//     XX X
//      XXX
//    XXXXX
//       XX
//       XX
//      XXX
//     XXXX
//    XXXXX
//   XXXXXX
//   XXXXXX
//         
//         
//         
//         
0x0001, 0x0019, 0x000D, 0x0007, 0x001F, 0x0003, 0x0003, 0x0007, 0x000F, 0x001F, 0x003F, 0x003F, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2A9
// X       
// X  XX   
// X XX    
// XXX     
// XXXXX   
// XX      
// XX      
// XXX     
// XXXX    
// XXXXX   
// XXXXXX  
// XXXXXX  
//         
//         
//         
//         
0x0080, 0x0098, 0x00B0, 0x00E0, 0x00F8, 0x00C0, 0x00C0, 0x00E0, 0x00F0, 0x00F8, 0x00FC, 0x00FC, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2AA
//        X
//      XXX
//        X
//        X
//     XXXX
//    XXXXX
//   XXXXXX
//   XXXXXX
//    XXXXX
//     XXXX
//   XXXXXX
//   XXXXXX
//         
//         
//         
//         
0x0001, 0x0007, 0x0001, 0x0001, 0x000F, 0x001F, 0x003F, 0x003F, 0x001F, 0x000F, 0x003F, 0x003F, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2AB
// XX      
// XXXX    
// XX      
// XX      
// XXXXX   
// XXXXXX  
// XXXXXXX 
// XXXXXXX 
// XXXXXX  
// XXXXX   
// XXXXXXX 
// XXXXXXX 
//         
//         
//         
//         
0x00C0, 0x00F0, 0x00C0, 0x00C0, 0x00F8, 0x00FC, 0x00FE, 0x00FE, 0x00FC, 0x00F8, 0x00FE, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2AC
//         
//         
//         
//  X X X  
//  X X X  
// X X X X 
// X X X X 
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0054, 0x0054, 0x00AA, 0x00AA, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2AD
//         
// XXXXXX  
// X       
// X       
// X       
// X  X    
// X  XX   
// XXXXXX  
//    XX   
//    X    
//         
//         
//         
//         
//         
//         
0x0000, 0x00FC, 0x0080, 0x0080, 0x0080, 0x0090, 0x0098, 0x00FC, 0x0018, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2AE
//         
//         
//  XXXX X 
//      X  
//     XX  
//   XXXX  
//  X X X  
//  XX  X  
//  X   X  
// X XXX X 
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x007A, 0x0004, 0x000C, 0x003C, 0x0054, 0x0064, 0x0044, 0x00BA, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2AF
//    X    
// XXXXXXX 
//    X    
// XXXXXXX 
//    X    
// XXXXXXX 
//    X    
//  XXXXX  
//   XXX   
//    X    
//         
//         
//         
//         
//         
//         
0x0010, 0x00FE, 0x0010, 0x00FE, 0x0010, 0x00FE, 0x0010, 0x007C, 0x0038, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2B0
//         
//         
//         
//         
//         
//         
//         
//        X
//       X 
//      X  
//       X 
//   XXXXXX
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0001, 0x0002, 0x0004, 0x0002, 0x003F, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2B1
//         
//         
//         
//         
//         
//         
//         
// XX      
//   X     
//    X    
//   X     
// XXXXXXX 
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x00C0, 0x0020, 0x0010, 0x0020, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2B2
//         
//         
//   XXXX  
//   X  X  
//   X  X  
//   X  X  
//   XX  XX
//     X   
//     X   
//     X   
//   XX    
//   XXXXXX
//         
//         
//         
//         
0x0000, 0x0000, 0x003C, 0x0024, 0x0024, 0x0024, 0x0033, 0x0008, 0x0008, 0x0008, 0x0030, 0x003F, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2B3
//         
//         
//    XXXX 
//    X  X 
//    X  X 
//    X  X 
// XXX  XX 
//     X   
//     X   
//     X   
//      XX 
// XXXXXXX 
//         
//         
//         
//         
0x0000, 0x0000, 0x001E, 0x0012, 0x0012, 0x0012, 0x00E6, 0x0008, 0x0008, 0x0008, 0x0006, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2B4
//         
//         
//       XX
//      X  
//     X   
//     X   
//      X  
//       X 
//      X  
//     X   
//    X    
//   XXXXXX
//         
//         
//         
//         
0x0000, 0x0000, 0x0003, 0x0004, 0x0008, 0x0008, 0x0004, 0x0002, 0x0004, 0x0008, 0x0010, 0x003F, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2B5
//         
//         
// XXX     
//    X    
//     XX  
//   XX  X 
//  X  XXX 
//   X     
//    X    
//     X   
//      X  
// XXXXXXX 
//         
//         
//         
//         
0x0000, 0x0000, 0x00E0, 0x0010, 0x000C, 0x0032, 0x004E, 0x0020, 0x0010, 0x0008, 0x0004, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2B6
//         
//      XXX
//     X   
//    X    
//    X    
//     X   
//      XX 
//       X 
//       X 
//       X 
//       X 
//   XXXXXX
//         
//         
//         
//         
0x0000, 0x0007, 0x0008, 0x0010, 0x0010, 0x0008, 0x0006, 0x0002, 0x0002, 0x0002, 0x0002, 0x003F, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2B7
//         
// XXXX    
//     X   
//      X  
//      X  
//     X   
//   XX    
//   X     
//   X     
//   X     
//   X     
// XXXXXXX 
//         
//         
//         
//         
0x0000, 0x00F0, 0x0008, 0x0004, 0x0004, 0x0008, 0x0030, 0x0020, 0x0020, 0x0020, 0x0020, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2B8
//        X
//    XX  X
//     XX X
//      XX 
//    XXX  
//       X 
//       X 
//      X  
//     X   
//    X    
//   X     
//   XXXXXX
//         
//         
//         
//         
0x0001, 0x0019, 0x000D, 0x0006, 0x001C, 0x0002, 0x0002, 0x0004, 0x0008, 0x0010, 0x0020, 0x003F, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2B9
// X       
// X  XX   
// X XX    
//  XX     
//   XXX   
//  X      
//  X      
//   X     
//    X    
//     X   
//      X  
// XXXXXX  
//         
//         
//         
//         
0x0080, 0x0098, 0x00B0, 0x0060, 0x0038, 0x0040, 0x0040, 0x0020, 0x0010, 0x0008, 0x0004, 0x00FC, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2BA
//        X
//      XX 
//        X
//        X
//     XXX 
//    X    
//   X     
//   X     
//    X    
//     X   
//   XX    
//   XXXXXX
//         
//         
//         
//         
0x0001, 0x0006, 0x0001, 0x0001, 0x000E, 0x0010, 0x0020, 0x0020, 0x0010, 0x0008, 0x0030, 0x003F, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2BB
// XX      
//   XX    
// XX      
// XX      
//   XXX   
//      X  
//       X 
//       X 
//      X  
//     X   
//      XX 
// XXXXXXX 
//         
//         
//         
//         
0x00C0, 0x0030, 0x00C0, 0x00C0, 0x0038, 0x0004, 0x0002, 0x0002, 0x0004, 0x0008, 0x0006, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2BC
// XXX     
//  X XX XX
//  X X X X
//  X X X X
//    X   X
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x00E0, 0x005B, 0x0055, 0x0055, 0x0011, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2BD
//         
//  XXXXX  
// X     X 
// X XXX X 
// X X X X 
// X XX  X 
// X X X X 
// X X X X 
// X     X 
//  XXXXX  
//         
//         
//         
//         
//         
//         
0x0000, 0x007C, 0x0082, 0x00BA, 0x00AA, 0x00B2, 0x00AA, 0x00AA, 0x0082, 0x007C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2BE
//         
//  X      
// X X   X 
// XXX  X  
// X X X   
//    X XX 
//   X X   
//  X   X  
// X     X 
//     XX  
//         
//         
//         
//         
//         
//         
0x0000, 0x0040, 0x00A2, 0x00E4, 0x00A8, 0x0016, 0x0028, 0x0044, 0x0082, 0x000C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2BF
//         
//         
//         
//         
//         
//         
//    X    
//    X    
//    X    
//   XXX   
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0010, 0x0010, 0x0010, 0x0038, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2C0
//         
//         
//         
//         
//  XX XX  
// X  X  X 
// X     X 
//  X   X  
//   X X   
//    X    
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x006C, 0x0092, 0x0082, 0x0044, 0x0028, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2C1
//         
//         
//    X    
//   X X   
//  X   X  
// X     X 
// X     X 
//  XX XX  
//    X    
//    X    
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0010, 0x0028, 0x0044, 0x0082, 0x0082, 0x006C, 0x0010, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2C2
//         
//         
//         
//    X    
//   X X   
//  X   X  
// X     X 
//  X   X  
//   X X   
//    X    
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0010, 0x0028, 0x0044, 0x0082, 0x0044, 0x0028, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2C3
//         
//         
//         
//    X    
//   X X   
//    X    
//  X X X  
// X XXX X 
//  X X X  
//    X    
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0010, 0x0028, 0x0010, 0x0054, 0x00BA, 0x0054, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2C4
//         
//         
//         
//         
//  XX XX  
// XXXXXXX 
// XXXXXXX 
//  XXXXX  
//   XXX   
//    X    
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x006C, 0x00FE, 0x00FE, 0x007C, 0x0038, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2C5
//         
//         
//    X    
//   XXX   
//  XXXXX  
// XXXXXXX 
// XXXXXXX 
//  XXXXX  
//    X    
//    X    
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0010, 0x0038, 0x007C, 0x00FE, 0x00FE, 0x007C, 0x0010, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2C6
//         
//         
//         
//    X    
//   XXX   
//  XXXXX  
// XXXXXXX 
//  XXXXX  
//   XXX   
//    X    
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0010, 0x0038, 0x007C, 0x00FE, 0x007C, 0x0038, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2C7
//         
//         
//         
//    X    
//   XXX   
//    X    
//  X X X  
// XXXXXXX 
//  X X X  
//    X    
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0010, 0x0038, 0x0010, 0x0054, 0x00FE, 0x0054, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2C8
// XXXXXXXX
// XXXXXXXX
// XXXXXXXX
// XXXXXXXX
// X  X  XX
//  XX XX X
//  XXXXX X
// X XXX XX
// XX X XXX
// XXX XXXX
// XXXXXXXX
//         
//         
//         
//         
//         
0x00FF, 0x00FF, 0x00FF, 0x00FF, 0x0093, 0x006D, 0x007D, 0x00BB, 0x00D7, 0x00EF, 0x00FF, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2C9
// XXXXXXXX
// XXXXXXXX
// XXX XXXX
// XX X XXX
// X XXX XX
//  XXXXX X
//  XXXXX X
// X  X  XX
// XXX XXXX
// XXX XXXX
// XXXXXXXX
//         
//         
//         
//         
//         
0x00FF, 0x00FF, 0x00EF, 0x00D7, 0x00BB, 0x007D, 0x007D, 0x0093, 0x00EF, 0x00EF, 0x00FF, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2CA
// XXXXXXXX
// XXXXXXXX
// XXXXXXXX
// XXX XXXX
// XX X XXX
// X XXX XX
//  XXXXX X
// X XXX XX
// XX X XXX
// XXX XXXX
// XXXXXXXX
//         
//         
//         
//         
//         
0x00FF, 0x00FF, 0x00FF, 0x00EF, 0x00D7, 0x00BB, 0x007D, 0x00BB, 0x00D7, 0x00EF, 0x00FF, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2CB
// XXXXXXXX
// XXXXXXXX
// XXXXXXXX
// XXX XXXX
// XX   XXX
// XXX XXXX
// X X X XX
//        X
// X X X XX
// XXX XXXX
// XXXXXXXX
//         
//         
//         
//         
//         
0x00FF, 0x00FF, 0x00FF, 0x00EF, 0x00C7, 0x00EF, 0x00AB, 0x0001, 0x00AB, 0x00EF, 0x00FF, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2CC
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2CD
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2CE
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2CF
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2D0
//         
//     XX  
//    X  X 
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//         
//         
0x0000, 0x000C, 0x0012, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0000, 0x0000, 
// Character 0x2D1
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//         
//         
0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0000, 0x0000, 
// Character 0x2D2
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
// X  X    
//  XX     
//         
//         
0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0090, 0x0060, 0x0000, 0x0000, 
// Character 0x2D3
//         
//     XX  
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//         
//         
0x0000, 0x000C, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0000, 0x0000, 
// Character 0x2D4
//         
//  XX     
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//         
//         
0x0000, 0x0060, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0000, 0x0000, 
// Character 0x2D5
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//   X     
//  X      
//   X     
//    X    
//    X    
//    X    
//    X    
//    X    
//         
//         
0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0020, 0x0040, 0x0020, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0000, 0x0000, 
// Character 0x2D6
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//     X   
//      X  
//     X   
//    X    
//    X    
//    X    
//    X    
//    X    
//         
//         
0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0008, 0x0004, 0x0008, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0000, 0x0000, 
// Character 0x2D7
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//  XX     
//         
//         
0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0060, 0x0000, 0x0000, 
// Character 0x2D8
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//     XX  
//         
//         
0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x000C, 0x0000, 0x0000, 
// Character 0x2D9
//         
// X     X 
// X     X 
// X     X 
// XXXXXXX 
// X     X 
// X     X 
// X     X 
//  X   X  
//   XXX   
//         
//         
//         
//         
//         
//         
0x0000, 0x0082, 0x0082, 0x0082, 0x00FE, 0x0082, 0x0082, 0x0082, 0x0044, 0x0038, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2DA
//         
// XXXXXXX 
//       X 
//       X 
//       X 
//   XXXXX 
//       X 
//       X 
//       X 
// XXXXXXX 
//         
//         
//         
//         
//         
//         
0x0000, 0x00FE, 0x0002, 0x0002, 0x0002, 0x003E, 0x0002, 0x0002, 0x0002, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2DB
//         
//         
// XXXXX   
//      X  
//       X 
//       X 
//      X  
// XXXXX   
//         
// XXXXXXX 
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x00F8, 0x0004, 0x0002, 0x0002, 0x0004, 0x00F8, 0x0000, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2DC
//         
//         
//   XXXXX 
//  X      
// X       
// X       
//  X      
//   XXXXX 
//         
// XXXXXXX 
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x003E, 0x0040, 0x0080, 0x0080, 0x0040, 0x003E, 0x0000, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2DD
//         
// XXXXXXX 
// X     X 
// X     X 
//  X   X  
//  X   X  
//   X X   
//   X X   
//    X    
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x00FE, 0x0082, 0x0082, 0x0044, 0x0044, 0x0028, 0x0028, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2DE
//         
//         
//  XX     
//    XX   
//      X  
//   XX  X 
//  X    X 
//  X    X 
//   X  X  
//    XX   
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0060, 0x0018, 0x0004, 0x0032, 0x0042, 0x0042, 0x0024, 0x0018, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2DF
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2E0
//         
//    X    
//    X    
//   X X   
// XXX XXX 
//  X   X  
//   X X   
//  X X X  
//  XX XX  
//  X   X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0010, 0x0010, 0x0028, 0x00EE, 0x0044, 0x0028, 0x0054, 0x006C, 0x0044, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2E1
//         
//    X    
//    X    
//   XXX   
// XXXXXXX 
//  XXXXX  
//   XXX   
//  XXXXX  
//  XX XX  
//  X   X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0010, 0x0010, 0x0038, 0x00FE, 0x007C, 0x0038, 0x007C, 0x006C, 0x0044, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2E2
//         
//         
//         
//         
//         
//         
//         
//         
//    X    
//    X    
//     X   
//     X   
//   XX    
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0010, 0x0010, 0x0008, 0x0008, 0x0030, 0x0000, 0x0000, 0x0000, 
// Character 0x2E3
//         
//         
//  XXXXX  
//   XXX   
//    X    
// XXXXXXX 
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x007C, 0x0038, 0x0010, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2E4
//         
//         
//         
//         
//  X   X  
// X X X X 
//    X    
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0044, 0x00AA, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2E5
//         
//         
//         
//     XXX 
//   XX    
// XX      
//   XX    
//     XXX 
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x000E, 0x0030, 0x00C0, 0x0030, 0x000E, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2E6
//         
//         
//         
// XXX     
//    XX   
//      XX 
//    XX   
// XXX     
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x00E0, 0x0018, 0x0006, 0x0018, 0x00E0, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2E7
//         
// XXXXXXX 
// X  X  X 
// X  X  X 
// X  X  X 
// X  X  X 
// X  X  X 
// X  X  X 
// X  X  X 
// XXXXXXX 
//         
//         
//         
//         
//         
//         
0x0000, 0x00FE, 0x0092, 0x0092, 0x0092, 0x0092, 0x0092, 0x0092, 0x0092, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2E8
//         
//         
//         
//         
//         
//         
// XXXXXXXX
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x00FF, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2E9
//         
//         
//         
//         
//         
//         
//   XXXX  
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x003C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2EA
//         
//  XXXX   
//  X  X   
//  X  X   
//  X  X   
//  X  X   
//  X  X   
//  X  X   
//  X  X   
//  XXXX   
//         
//         
//         
//         
//         
//         
0x0000, 0x0078, 0x0048, 0x0048, 0x0048, 0x0048, 0x0048, 0x0048, 0x0048, 0x0078, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2EB
//         
//   XXX   
//  X   X  
// X     X 
// X     X 
//  X   X  
//   XXX   
//    X    
//    X    
//  XXXXX  
//    X    
//    X    
//         
//         
//         
//         
0x0000, 0x0038, 0x0044, 0x0082, 0x0082, 0x0044, 0x0038, 0x0010, 0x0010, 0x007C, 0x0010, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2EC
//         
//         
//     XXX 
//      XX 
//     X X 
//   XXX   
//  X   X  
// X     X 
//  X   X  
//   XXX   
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x000E, 0x0006, 0x000A, 0x0038, 0x0044, 0x0082, 0x0044, 0x0038, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2ED
//         
//         
//         
//       X 
//         
//     X   
//         
//   X     
//         
// X       
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0002, 0x0000, 0x0008, 0x0000, 0x0020, 0x0000, 0x0080, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2EE
//         
//  XXXXX  
// X     X 
// X     X 
// X     X 
// X     X 
// X     X 
// X     X 
// X     X 
//  XXXXX  
//         
//         
//         
//         
//         
//         
0x0000, 0x007C, 0x0082, 0x0082, 0x0082, 0x0082, 0x0082, 0x0082, 0x0082, 0x007C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2EF
//         
//         
//   XXX   
//  X   X  
//  X   X  
//  X   X  
//  X   X  
//   XXX   
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0038, 0x0044, 0x0044, 0x0044, 0x0044, 0x0038, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2F0
//         
//         
//         
//         
//   XXX   
//  XXXXX  
//  XXXXX  
//   XXX   
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0038, 0x007C, 0x007C, 0x0038, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2F1
//         
//   XXX   
//  X   X  
// X XXX X 
// X  X  X 
// X  X  X 
// X  X  X 
// X  X  X 
//  X   X  
//   XXX   
//         
//         
//         
//         
//         
//         
0x0000, 0x0038, 0x0044, 0x00BA, 0x0092, 0x0092, 0x0092, 0x0092, 0x0044, 0x0038, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2F2
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2F3
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2F4
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2F5
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2F6
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2F7
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2F8
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2F9
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2FA
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2FB
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2FC
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2FD
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2FE
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x2FF
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x300
//         
//  X   X  
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0044, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x301
//         
//     X   
//    X    
//   X     
//  X      
//   X     
//    X    
//     X   
//         
//  XXXX   
//         
//         
//         
//         
//         
//         
0x0000, 0x0008, 0x0010, 0x0020, 0x0040, 0x0020, 0x0010, 0x0008, 0x0000, 0x0078, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x302
//         
//         
//         
// X     X 
//  X   X  
//   X X   
//    X    
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0082, 0x0044, 0x0028, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x303
//         
//         
//       X 
//      X  
// XXXXXXX 
//    X    
// XXXXXXX 
//  X      
// X       
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0002, 0x0004, 0x00FE, 0x0010, 0x00FE, 0x0040, 0x0080, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x304
//         
//         
//         
//    X    
//         
// XXXXXXX 
//         
//    X    
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0010, 0x0000, 0x00FE, 0x0000, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x305
//         
//         
//         
//  X   X  
//   X X   
//    X    
//   X X   
//  X   X  
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0044, 0x0028, 0x0010, 0x0028, 0x0044, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x306
//         
// XXXXXXX 
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x307
//         
//         
//         
//         
//  XX  X  
// X  XX   
// X   X   
// X   X   
// X  XX   
//  XX  X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0064, 0x0098, 0x0088, 0x0088, 0x0098, 0x0064, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x308
//         
//         
//         
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
// XXXXXXX 
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x309
//         
//         
//         
//         
//  XXXX   
// X    X  
// X    X  
// X    X  
// X    X  
// X    X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0078, 0x0084, 0x0084, 0x0084, 0x0084, 0x0084, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x30A
//   X     
//   X     
//   X     
//   X     
//   X     
//   X     
//   X     
//   X     
//   X     
//   X     
//   XXXXX 
//         
//         
//         
//         
//         
0x0020, 0x0020, 0x0020, 0x0020, 0x0020, 0x0020, 0x0020, 0x0020, 0x0020, 0x0020, 0x003E, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x30B
//         
//         
//         
//   XXXXX 
//  X      
// X       
// XXXXX   
// X       
//  X      
//   XXXXX 
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x003E, 0x0040, 0x0080, 0x00F8, 0x0080, 0x0040, 0x003E, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x30C
//         
// XXXXXXX 
// X     X 
// X     X 
//  X   X  
//  X   X  
//   X X   
//   X X   
//    X    
//    X    
//         
//         
//         
//         
//         
//         
0x0000, 0x00FE, 0x0082, 0x0082, 0x0044, 0x0044, 0x0028, 0x0028, 0x0010, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x30D
//         
//    X    
//    X    
//   X X   
//   X X   
//  X   X  
//  X   X  
// X     X 
// X     X 
// XXXXXXX 
//         
//         
//         
//         
//         
//         
0x0000, 0x0010, 0x0010, 0x0028, 0x0028, 0x0044, 0x0044, 0x0082, 0x0082, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x30E
//         
//         
//         
//         
//  XXX    
//    X    
//    X    
//    X    
//    X    
//    XXX  
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0070, 0x0010, 0x0010, 0x0010, 0x0010, 0x001C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x30F
//         
//         
//         
//         
//   XXX   
//  X   X  
//   XXX   
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0038, 0x0044, 0x0038, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x310
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//         
//         
//         
//         
//         
0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x311
//         
//         
//         
// XXXXXXX 
//    X    
//    X    
//    X    
//    X    
//    X    
//    X    
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x00FE, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x312
//         
//         
//  XXXXX  
// X     X 
// X     X 
// X     X 
// X     X 
// X     X 
//  XXXXX  
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x007C, 0x0082, 0x0082, 0x0082, 0x0082, 0x0082, 0x007C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x313
//         
//         
//         
//  XXXX   
// X    X  
// XX   X  
// X XXX   
//  X      
//   X     
//   X     
//  X      
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0078, 0x0084, 0x00C4, 0x00B8, 0x0040, 0x0020, 0x0020, 0x0040, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x314
// XXXXX   
// X       
// X       
// X       
// X       
// X       
// X       
// X       
// X       
// X       
// X       
//         
//         
//         
//         
//         
0x00F8, 0x0080, 0x0080, 0x0080, 0x0080, 0x0080, 0x0080, 0x0080, 0x0080, 0x0080, 0x0080, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x315
//         
//    X    
//    X    
//    X    
//    X    
//    X    
// X  X  X 
//  X X X  
//   XXX   
//    X    
//         
//         
//         
//         
//         
//         
0x0000, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0092, 0x0054, 0x0038, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x316
//         
//         
//         
//         
// X    X  
// X    X  
// X    X  
// X    X  
// X    X  
//  XXXX   
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0084, 0x0084, 0x0084, 0x0084, 0x0084, 0x0078, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x317
//         
//         
//         
// XXXXXX  
//       X 
//       X 
//       X 
// XXXXXX  
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x00FC, 0x0002, 0x0002, 0x0002, 0x00FC, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x318
//         
//    X    
//   XXX   
//  X X X  
// X  X  X 
//    X    
//    X    
//    X    
//    X    
//    X    
//         
//         
//         
//         
//         
//         
0x0000, 0x0010, 0x0038, 0x0054, 0x0092, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x319
//         
//         
//         
//  XXXXXX 
// X       
// X       
// X       
//  XXXXXX 
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x007E, 0x0080, 0x0080, 0x0080, 0x007E, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x31A
//         
//         
//    X    
//   X     
//  X      
// XXXXXXX 
//  X      
//   X     
//    X    
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0010, 0x0020, 0x0040, 0x00FE, 0x0040, 0x0020, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x31B
//         
//         
// X       
// X       
// X       
// XXXXXXX 
// X       
// X       
// X       
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0080, 0x0080, 0x0080, 0x00FE, 0x0080, 0x0080, 0x0080, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x31C
//         
//         
//    X    
//     X   
//      X  
// XXXXXXX 
//      X  
//     X   
//    X    
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0010, 0x0008, 0x0004, 0x00FE, 0x0004, 0x0008, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x31D
//         
//   X     
//    X    
//     X   
//      X  
//     X   
//    X    
//   X     
//         
//   XXXX  
//         
//         
//         
//         
//         
//         
0x0000, 0x0020, 0x0010, 0x0008, 0x0004, 0x0008, 0x0010, 0x0020, 0x0000, 0x003C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x31E
//         
//         
//    X    
//   X X   
//  X   X  
// X     X 
//  X   X  
//   X X   
//    X    
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0010, 0x0028, 0x0044, 0x0082, 0x0044, 0x0028, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x31F
// XXXXXXX 
// X     X 
// X     X 
// X     X 
// X     X 
// X     X 
// X     X 
// X     X 
// X     X 
// X     X 
// XXXXXXX 
//         
//         
//         
//         
//         
0x00FE, 0x0082, 0x0082, 0x0082, 0x0082, 0x0082, 0x0082, 0x0082, 0x0082, 0x0082, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x320
//         
//         
//       X 
//       X 
//       X 
// XXXXXXX 
//       X 
//       X 
//       X 
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0002, 0x0002, 0x0002, 0x00FE, 0x0002, 0x0002, 0x0002, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x321
//         
//         
//         
// XXXXXXX 
//    X    
//    X    
//    X    
//    X    
//    X    
// XXXXXXX 
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x00FE, 0x0010, 0x0010, 0x0010, 0x0010, 0x0010, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x322
//         
//         
//         
//    X    
//   XXX   
//  X X X  
//   XXX   
//    X    
//    X    
// XXXXXXX 
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0010, 0x0038, 0x0054, 0x0038, 0x0010, 0x0010, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x323
// XXXXXXX 
// X     X 
// X     X 
// X  X  X 
// X X X X 
// XX   XX 
// X     X 
// X     X 
// X     X 
// X     X 
// XXXXXXX 
//         
//         
//         
//         
//         
0x00FE, 0x0082, 0x0082, 0x0092, 0x00AA, 0x00C6, 0x0082, 0x0082, 0x0082, 0x0082, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x324
//         
//    X    
//    X    
//   X X   
//   X X   
//  X   X  
//  X   X  
// X     X 
// X  XX X 
// XXXXXXX 
//    X    
//   X     
//         
//         
//         
//         
0x0000, 0x0010, 0x0010, 0x0028, 0x0028, 0x0044, 0x0044, 0x0082, 0x009A, 0x00FE, 0x0010, 0x0020, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x325
//         
//         
//  XXXXX  
// X     X 
// X XXX X 
// XX   XX 
// X XXX X 
// X     X 
//  XXXXX  
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x007C, 0x0082, 0x00BA, 0x00C6, 0x00BA, 0x0082, 0x007C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x326
//         
// X       
// X       
// X       
// X       
// XXXXXXX 
// X       
// X       
// X       
// XXXXXXX 
//         
//         
//         
//         
//         
//         
0x0000, 0x0080, 0x0080, 0x0080, 0x0080, 0x00FE, 0x0080, 0x0080, 0x0080, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x327
// XXXXXXX 
// X     X 
// X     X 
// X    XX 
// XXXXXXX 
// X  X  X 
// XXXXXXX 
// XX    X 
// X     X 
// X     X 
// XXXXXXX 
//         
//         
//         
//         
//         
0x00FE, 0x0082, 0x0082, 0x0086, 0x00FE, 0x0092, 0x00FE, 0x00C2, 0x0082, 0x0082, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x328
//         
//  XX   X 
// X  X  X 
// X   XX  
//         
// X     X 
//  X   X  
//   X X   
//    X    
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0062, 0x0092, 0x008C, 0x0000, 0x0082, 0x0044, 0x0028, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x329
//         
//         
//         
// XXXXXXX 
//   XXX   
//  X X X  
//   XXX   
//    X    
//    X    
//    X    
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x00FE, 0x0038, 0x0054, 0x0038, 0x0010, 0x0010, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x32A
// XXXXXXX 
// X     X 
// X     X 
// X     X 
// XX   XX 
// X X X X 
// X  X  X 
// X     X 
// X     X 
// X     X 
// XXXXXXX 
//         
//         
//         
//         
//         
0x00FE, 0x0082, 0x0082, 0x0082, 0x00C6, 0x00AA, 0x0092, 0x0082, 0x0082, 0x0082, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x32B
//         
//         
//         
//         
// X    X  
// X    X  
// X    X  
// X    X  
// X  XXX  
//  XXXX   
//    X    
//   X     
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0084, 0x0084, 0x0084, 0x0084, 0x009C, 0x0078, 0x0010, 0x0020, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x32C
// XXXXXXX 
// X     X 
// X X   X 
// X  X  X 
// X   X X 
// X    XX 
// X   X X 
// X  X  X 
// X X   X 
// X     X 
// XXXXXXX 
//         
//         
//         
//         
//         
0x00FE, 0x0082, 0x00A2, 0x0092, 0x008A, 0x0086, 0x008A, 0x0092, 0x00A2, 0x0082, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x32D
//         
// X     X 
// X     X 
//  X   X  
// XXXXXXX 
//    X    
// XXXXXXX 
//    X    
//    X    
//    X    
//         
//         
//         
//         
//         
//         
0x0000, 0x0082, 0x0082, 0x0044, 0x00FE, 0x0010, 0x00FE, 0x0010, 0x0010, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x32E
// XXXXXXX 
// X X   X 
// X  X  X 
// X   X X 
// X    XX 
// X   X X 
// X  X  X 
// X X   X 
// X     X 
// X XXXXX 
// XXXXXXX 
//         
//         
//         
//         
//         
0x00FE, 0x00A2, 0x0092, 0x008A, 0x0086, 0x008A, 0x0092, 0x00A2, 0x0082, 0x00BE, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x32F
//         
//  XX   X 
// X  X  X 
// X   XX  
//         
//    X    
//   X X   
//  X   X  
// X     X 
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0062, 0x0092, 0x008C, 0x0000, 0x0010, 0x0028, 0x0044, 0x0082, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x330
//    X    
//    X    
//    X    
//   XXX   
//   XXX   
//  X X X  
//  X X X  
// X  X  X 
// X  X  X 
// XXXXXXX 
//    X    
//         
//         
//         
//         
//         
0x0010, 0x0010, 0x0010, 0x0038, 0x0038, 0x0054, 0x0054, 0x0092, 0x0092, 0x00FE, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x331
// XXXXXXX 
// X     X 
// X     X 
// X     X 
// XXX   X 
// X  X  X 
// X   XXX 
// X     X 
// X     X 
// X     X 
// XXXXXXX 
//         
//         
//         
//         
//         
0x00FE, 0x0082, 0x0082, 0x0082, 0x00E2, 0x0092, 0x008E, 0x0082, 0x0082, 0x0082, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x332
//   XXXX  
//   X     
//   X     
//   X     
//   X     
// XXXXXXX 
//   X     
//   X     
//   X     
//   X     
//   XXXX  
//         
//         
//         
//         
//         
0x003C, 0x0020, 0x0020, 0x0020, 0x0020, 0x00FE, 0x0020, 0x0020, 0x0020, 0x0020, 0x003C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x333
// XXXXXXX 
// X     X 
// X  X  X 
// X X   X 
// XX    X 
// XXXXXXX 
// XX    X 
// X X   X 
// X  X  X 
// X     X 
// XXXXXXX 
//         
//         
//         
//         
//         
0x00FE, 0x0082, 0x0092, 0x00A2, 0x00C2, 0x00FE, 0x00C2, 0x00A2, 0x0092, 0x0082, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x334
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x335
// XXXXXXX 
// X     X 
// X     X 
// X     X 
// X     X 
// XXXXXXX 
// X     X 
// X     X 
// X     X 
// X     X 
// XXXXXXX 
//         
//         
//         
//         
//         
0x00FE, 0x0082, 0x0082, 0x0082, 0x0082, 0x00FE, 0x0082, 0x0082, 0x0082, 0x0082, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x336
//         
//         
//       X 
//      X  
//     X   
// XXXXXXX 
//   X     
//  X      
// X       
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0002, 0x0004, 0x0008, 0x00FE, 0x0020, 0x0040, 0x0080, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x337
//    X    
// XXXXXXX 
// X  X  X 
// X  X  X 
//  X X X  
//  X X X  
//   XXX   
//   XXX   
//    X    
//    X    
//    X    
//         
//         
//         
//         
//         
0x0010, 0x00FE, 0x0092, 0x0092, 0x0054, 0x0054, 0x0038, 0x0038, 0x0010, 0x0010, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x338
// XXXXXXX 
// X     X 
// X   X X 
// X  X  X 
// X X   X 
// XX    X 
// X X   X 
// X  X  X 
// X   X X 
// X     X 
// XXXXXXX 
//         
//         
//         
//         
//         
0x00FE, 0x0082, 0x008A, 0x0092, 0x00A2, 0x00C2, 0x00A2, 0x0092, 0x008A, 0x0082, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x339
//   XXXX  
//      X  
//      X  
//      X  
//      X  
// XXXXXXX 
//      X  
//      X  
//      X  
//      X  
//   XXXX  
//         
//         
//         
//         
//         
0x003C, 0x0004, 0x0004, 0x0004, 0x0004, 0x00FE, 0x0004, 0x0004, 0x0004, 0x0004, 0x003C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x33A
// XXXXXXX 
// X     X 
// X  X  X 
// X   X X 
// X    XX 
// XXXXXXX 
// X    XX 
// X   X X 
// X  X  X 
// X     X 
// XXXXXXX 
//         
//         
//         
//         
//         
0x00FE, 0x0082, 0x0092, 0x008A, 0x0086, 0x00FE, 0x0086, 0x008A, 0x0092, 0x0082, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x33B
//    X    
//    X    
//    X    
//  XXXXXX 
// X  X    
// X  X    
// X  X    
//  XXXXXX 
//    X    
//    X    
//    X    
//         
//         
//         
//         
//         
0x0010, 0x0010, 0x0010, 0x007E, 0x0090, 0x0090, 0x0090, 0x007E, 0x0010, 0x0010, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x33C
//         
//         
// X       
//  X      
//   X     
// XXXXXXX 
//     X   
//      X  
//       X 
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0080, 0x0040, 0x0020, 0x00FE, 0x0008, 0x0004, 0x0002, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x33D
//         
// XXXXXXX 
// X     X 
// X     X 
//  XX  XX 
// XX X XX 
// X X XX  
//   XXX   
//    X    
//    X    
//         
//         
//         
//         
//         
//         
0x0000, 0x00FE, 0x0082, 0x0082, 0x0066, 0x00D6, 0x00AC, 0x0038, 0x0010, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x33E
// XXXXXXX 
// X     X 
// X     X 
// X     X 
// XXXXXXX 
// X     X 
// XXXXXXX 
// X     X 
// X     X 
// X     X 
// XXXXXXX 
//         
//         
//         
//         
//         
0x00FE, 0x0082, 0x0082, 0x0082, 0x00FE, 0x0082, 0x00FE, 0x0082, 0x0082, 0x0082, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x33F
//   XXXX  
//   X     
//   X     
//   X     
//   XXX   
//   X  X  
//   XXX   
//   X     
//   X     
//   X     
//   XXXX  
//         
//         
//         
//         
//         
0x003C, 0x0020, 0x0020, 0x0020, 0x0038, 0x0024, 0x0038, 0x0020, 0x0020, 0x0020, 0x003C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x340
// XXXXXXX 
// X     X 
// X  X  X 
// X XXX X 
// XX X XX 
// X  X  X 
// X  X  X 
// X  X  X 
// X  X  X 
// X  X  X 
// XXXXXXX 
//         
//         
//         
//         
//         
0x00FE, 0x0082, 0x0092, 0x00BA, 0x00D6, 0x0092, 0x0092, 0x0092, 0x0092, 0x0092, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x341
//         
//   XXX   
//  X   X  
//  X   X  
//  XX  XX 
// XX X XX 
// XX  XX  
//  X   X  
//  X   X  
//   XXX   
//         
//         
//         
//         
//         
//         
0x0000, 0x0038, 0x0044, 0x0044, 0x0066, 0x00D6, 0x00CC, 0x0044, 0x0044, 0x0038, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x342
//         
//         
//  XXXXX  
// X     X 
// X     X 
// XXXXXXX 
// X     X 
// X     X 
//  XXXXX  
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x007C, 0x0082, 0x0082, 0x00FE, 0x0082, 0x0082, 0x007C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x343
//         
//         
//         
//         
//  XXXX   
// XX  XX  
// X XX X  
// X    X  
// X    X  
// X    X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0078, 0x00CC, 0x00B4, 0x0084, 0x0084, 0x0084, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x344
//         
//  X   X  
//   X X   
//    X    
//   X X   
//  X   X  
//   X X   
//    X    
//   X X   
//  X   X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0044, 0x0028, 0x0010, 0x0028, 0x0044, 0x0028, 0x0010, 0x0028, 0x0044, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x345
//   XXXX  
//      X  
//      X  
//      X  
//    XXX  
//   X  X  
//    XXX  
//      X  
//      X  
//      X  
//   XXXX  
//         
//         
//         
//         
//         
0x003C, 0x0004, 0x0004, 0x0004, 0x001C, 0x0024, 0x001C, 0x0004, 0x0004, 0x0004, 0x003C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x346
// XXXXXXX 
// X  X  X 
// X  X  X 
// X  X  X 
// X  X  X 
// X  X  X 
// XX X XX 
// X XXX X 
// X  X  X 
// X     X 
// XXXXXXX 
//         
//         
//         
//         
//         
0x00FE, 0x0092, 0x0092, 0x0092, 0x0092, 0x0092, 0x00D6, 0x00BA, 0x0092, 0x0082, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x347
//         
//         
//         
// X  X  X 
//  XX XX  
//  XX XX  
// X  X  X 
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0092, 0x006C, 0x006C, 0x0092, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x348
//         
//       X 
//  XXXXXX 
// X    XX 
// X   X X 
// X  X  X 
// X X   X 
// XX    X 
// XXXXXX  
// X       
//         
//         
//         
//         
//         
//         
0x0000, 0x0002, 0x007E, 0x0086, 0x008A, 0x0092, 0x00A2, 0x00C2, 0x00FC, 0x0080, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x349
// XXXXXXX 
// X  X  X 
// X  X  X 
// X  X  X 
// X  X  X 
// X     X 
// X     X 
// X     X 
// X     X 
// X     X 
// XXXXXXX 
//         
//         
//         
//         
//         
0x00FE, 0x0092, 0x0092, 0x0092, 0x0092, 0x0082, 0x0082, 0x0082, 0x0082, 0x0082, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x34A
//    X    
//    X X  
//    XX   
//    X    
//   XX    
//  X X    
//   XX    
//    X    
//    XX   
//    X X  
//    X    
//         
//         
//         
//         
//         
0x0010, 0x0014, 0x0018, 0x0010, 0x0030, 0x0050, 0x0030, 0x0010, 0x0018, 0x0014, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x34B
//    X    
//    X    
//    X    
//    X    
//   XXX   
//  X X X  
//   XXX   
//    X    
//    X    
//    X    
//    X    
//         
//         
//         
//         
//         
0x0010, 0x0010, 0x0010, 0x0010, 0x0038, 0x0054, 0x0038, 0x0010, 0x0010, 0x0010, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x34C
// XXXXXXX 
// X     X 
// X     X 
// X     X 
// X XXX X 
// XX   XX 
// X XXX X 
// X     X 
// X     X 
// X     X 
// XXXXXXX 
//         
//         
//         
//         
//         
0x00FE, 0x0082, 0x0082, 0x0082, 0x00BA, 0x00C6, 0x00BA, 0x0082, 0x0082, 0x0082, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x34D
// XXXXXXX 
// X     X 
// X     X 
// X    XX 
// X   X X 
// X  X  X 
// X X   X 
// XX    X 
// X     X 
// X     X 
// XXXXXXX 
//         
//         
//         
//         
//         
0x00FE, 0x0082, 0x0082, 0x0086, 0x008A, 0x0092, 0x00A2, 0x00C2, 0x0082, 0x0082, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x34E
//    X    
//    X    
//  XXXXX  
// X  X  X 
// X  X  X 
// X  X  X 
// X  X  X 
// X  X  X 
//  XXXXX  
//    X    
//    X    
//         
//         
//         
//         
//         
0x0010, 0x0010, 0x007C, 0x0092, 0x0092, 0x0092, 0x0092, 0x0092, 0x007C, 0x0010, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x34F
// XXXXXXX 
// X     X 
// X     X 
// X  X  X 
// X     X 
// XXXXXXX 
// X     X 
// X  X  X 
// X     X 
// X     X 
// XXXXXXX 
//         
//         
//         
//         
//         
0x00FE, 0x0082, 0x0082, 0x0092, 0x0082, 0x00FE, 0x0082, 0x0092, 0x0082, 0x0082, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x350
//   XXXX  
//   X  X  
//   X  X  
//   X  X  
//   X  X  
//   X  X  
//   X  X  
//   X  X  
//   X  X  
//   X  X  
//   XXXX  
//         
//         
//         
//         
//         
0x003C, 0x0024, 0x0024, 0x0024, 0x0024, 0x0024, 0x0024, 0x0024, 0x0024, 0x0024, 0x003C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x351
// XXXXXXX 
// X     X 
// X     X 
// X XXX X 
// XX   XX 
// X     X 
// XX   XX 
// X XXX X 
// X     X 
// X     X 
// XXXXXXX 
//         
//         
//         
//         
//         
0x00FE, 0x0082, 0x0082, 0x00BA, 0x00C6, 0x0082, 0x00C6, 0x00BA, 0x0082, 0x0082, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x352
// XXXXXXX 
// X     X 
// X     X 
// XX    X 
// X X   X 
// X  X  X 
// X   X X 
// X    XX 
// X     X 
// X     X 
// XXXXXXX 
//         
//         
//         
//         
//         
0x00FE, 0x0082, 0x0082, 0x00C2, 0x00A2, 0x0092, 0x008A, 0x0086, 0x0082, 0x0082, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x353
//         
// X       
// XXXXXX  
// XX    X 
// X X   X 
// X  X  X 
// X   X X 
// X    XX 
//  XXXXXX 
//       X 
//         
//         
//         
//         
//         
//         
0x0000, 0x0080, 0x00FC, 0x00C2, 0x00A2, 0x0092, 0x008A, 0x0086, 0x007E, 0x0002, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x354
// XXXXXXX 
// X  X  X 
// X  X  X 
// X X X X 
// X X X X 
// XX   XX 
// XX   XX 
// X     X 
// X     X 
// XXXXXXX 
// XXXXXXX 
//         
//         
//         
//         
//         
0x00FE, 0x0092, 0x0092, 0x00AA, 0x00AA, 0x00C6, 0x00C6, 0x0082, 0x0082, 0x00FE, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x355
//    X    
//  X X    
//   XX    
//    X    
//    XX   
//    X X  
//    XX   
//    X    
//   XX    
//  X X    
//    X    
//         
//         
//         
//         
//         
0x0010, 0x0050, 0x0030, 0x0010, 0x0018, 0x0014, 0x0018, 0x0010, 0x0030, 0x0050, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x356
//         
//    X    
//    X    
//    X    
//    X    
//         
//         
//         
//    X    
//    X    
//         
//         
//         
//         
//         
//         
0x0000, 0x0010, 0x0010, 0x0010, 0x0010, 0x0000, 0x0000, 0x0000, 0x0010, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x357
// XXXXXXX 
// X     X 
// X  X  X 
// XX X XX 
// X XXX X 
// X XXX X 
// XX X XX 
// X  X  X 
// X     X 
// X     X 
// XXXXXXX 
//         
//         
//         
//         
//         
0x00FE, 0x0082, 0x0092, 0x00D6, 0x00BA, 0x00BA, 0x00D6, 0x0092, 0x0082, 0x0082, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x358
// XXXXXXX 
// X  X  X 
// X  X  X 
// X  X  X 
// X  X  X 
// X  X  X 
// X  X  X 
// X  X  X 
// X  X  X 
// X  X  X 
// XXXXXXX 
//         
//         
//         
//         
//         
0x00FE, 0x0092, 0x0092, 0x0092, 0x0092, 0x0092, 0x0092, 0x0092, 0x0092, 0x0092, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x359
//         
//         
//  XXXXX  
// X  X  X 
// XX X XX 
// X XXX X 
// XX X XX 
// X  X  X 
//  XXXXX  
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x007C, 0x0092, 0x00D6, 0x00BA, 0x00D6, 0x0092, 0x007C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x35A
// XXXXXXX 
// XXXXXXX 
// X     X 
// X     X 
// XX   XX 
// XX   XX 
// X X X X 
// X X X X 
// X  X  X 
// X  X  X 
// XXXXXXX 
//         
//         
//         
//         
//         
0x00FE, 0x00FE, 0x0082, 0x0082, 0x00C6, 0x00C6, 0x00AA, 0x00AA, 0x0092, 0x0092, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x35B
//         
//         
//         
//         
//         
// XXXXXXX 
//         
//         
//    XX   
//    XX   
//    X    
//   X     
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x00FE, 0x0000, 0x0000, 0x0018, 0x0018, 0x0010, 0x0020, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x35C
//         
//         
//  XXXXX  
// XX   XX 
// X X X X 
// X  X  X 
// X X X X 
// XX   XX 
//  XXXXX  
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x007C, 0x00C6, 0x00AA, 0x0092, 0x00AA, 0x00C6, 0x007C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x35D
//         
//         
//         
// XXXXXXX 
//    X    
// XXXXXXX 
//    X    
//    X    
//    X    
//    X    
//         
//         
//         
//         
//         
//         
0x0000, 0x0000, 0x0000, 0x00FE, 0x0010, 0x00FE, 0x0010, 0x0010, 0x0010, 0x0010, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x35E
// XXXXXXX 
// X   X X 
// X  X  X 
// X X   X 
// XX    X 
// X X   X 
// X  X  X 
// X   X X 
// XXXXX X 
// X     X 
// XXXXXXX 
//         
//         
//         
//         
//         
0x00FE, 0x008A, 0x0092, 0x00A2, 0x00C2, 0x00A2, 0x0092, 0x008A, 0x00FA, 0x0082, 0x00FE, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x35F
//         
//  X   X  
//         
//         
//   XXX   
//  X   X  
//   XXX   
//         
//         
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0044, 0x0000, 0x0000, 0x0038, 0x0044, 0x0038, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x360
//         
//  X   X  
//         
//  XXXXX  
// X     X 
// X     X 
// X     X 
// X     X 
//  XXXXX  
//         
//         
//         
//         
//         
//         
//         
0x0000, 0x0044, 0x0000, 0x007C, 0x0082, 0x0082, 0x0082, 0x0082, 0x007C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x361
//         
// X XXX X 
// XX   XX 
// X     X 
// X     X 
// X     X 
// X     X 
// X     X 
// XX   XX 
//  XXXXX  
//         
//         
//         
//         
//         
//         
0x0000, 0x00BA, 0x00C6, 0x0082, 0x0082, 0x0082, 0x0082, 0x0082, 0x00C6, 0x007C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x362
//         
// XXXXXXX 
// XX X XX 
// X  X  X 
// X  X  X 
// X  X  X 
// X  X  X 
// X  X  X 
// XX X XX 
//  XXXXX  
//         
//         
//         
//         
//         
//         
0x0000, 0x00FE, 0x00D6, 0x0092, 0x0092, 0x0092, 0x0092, 0x0092, 0x00D6, 0x007C, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x363
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x364
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x365
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x366
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x367
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x368
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x369
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x36A
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x36B
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x36C
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x36D
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x36E
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x36F
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x370
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x371
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x372
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x373
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x374
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x375
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x376
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x377
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x378
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x379
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x37A
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x37B
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x37C
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x37D
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x37E
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x37F
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x380
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x381
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x382
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x383
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x384
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x385
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x386
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x387
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x388
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x389
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x38A
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x38B
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x38C
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x38D
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x38E
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x38F
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x390
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x391
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x392
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x393
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x394
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x395
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x396
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x397
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x398
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x399
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x39A
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x39B
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x39C
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x39D
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x39E
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x39F
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3A0
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3A1
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3A2
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3A3
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3A4
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3A5
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3A6
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3A7
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3A8
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3A9
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3AA
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3AB
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3AC
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3AD
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3AE
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3AF
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3B0
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3B1
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3B2
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3B3
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3B4
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3B5
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3B6
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3B7
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3B8
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3B9
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3BA
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3BB
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3BC
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3BD
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3BE
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3BF
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3C0
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3C1
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3C2
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3C3
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3C4
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3C5
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3C6
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3C7
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3C8
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3C9
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3CA
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3CB
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3CC
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3CD
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3CE
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3CF
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3D0
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3D1
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3D2
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3D3
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3D4
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3D5
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3D6
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3D7
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3D8
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3D9
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3DA
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3DB
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3DC
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3DD
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3DE
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3DF
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3E0
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3E1
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3E2
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3E3
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3E4
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3E5
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3E6
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3E7
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3E8
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3E9
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3EA
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3EB
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3EC
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3ED
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3EE
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3EF
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3F0
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3F1
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3F2
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3F3
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3F4
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3F5
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3F6
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3F7
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3F8
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 
// Character 0x3F9
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//  X X X  
//         
//         
//         
//         
//         
//         
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000,
// 3FAh-3FFh copied from U63 965115 -2- on 13 December 2026: the table used to stop at 3F9h, so ESC L
// 5Ah-5Fh fell back to the main set and drew z { | } ~ (Tdv2200GraphicSetsRenderTests).
// Character 0x3FA
//        
// X X X  
//        
//        
//        
// X X X  
//        
//        
//        
// X X X  
//        
//        
//        
//        
//        
//        
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000,
// Character 0x3FB
//        
// X X X  
//        
//        
//        
// X X X  
//        
//        
//        
// X X X  
//        
//        
//        
//        
//        
//        
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000,
// Character 0x3FC
//        
// X X X  
//        
//        
//        
// X X X  
//        
//        
//        
// X X X  
//        
//        
//        
//        
//        
//        
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000,
// Character 0x3FD
//        
// X X X  
//        
//        
//        
// X X X  
//        
//        
//        
// X X X  
//        
//        
//        
//        
//        
//        
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000,
// Character 0x3FE
//        
// X X X  
//        
//        
//        
// X X X  
//        
//        
//        
// X X X  
//        
//        
//        
//        
//        
//        
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000,
// Character 0x3FF
//        
// X X X  
//        
//        
//        
// X X X  
//        
//        
//        
// X X X  
//        
//        
//        
//        
//        
//        
0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0054, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000,
                    };
        }

        private int _characterSetVariant = 0;

        /// <summary>
        /// Active ISO 646 national variant for character set 1.
        /// 0 = International, 1 = Norwegian/Danish, 2 = Swedish, 3 = German.
        ///
        /// On a real TDV2200 the character-generator ROM displays national characters at the
        /// ISO 646 wire positions (0x5B-0x5E, 0x7B-0x7E) when the corresponding national variant
        /// is selected. The host sends 7-bit ASCII position bytes (e.g. '[' = 0x5B for Æ) and the
        /// terminal renders the national glyph. When this is non-International, GetFontBits remaps
        /// those wire positions to the national glyphs stored elsewhere in the ROM (0x00-0x1F range).
        /// </summary>
        public override int CharacterSetVariant
        {
            get => _characterSetVariant;
            set
            {
                if (value < 0 || value > 3) value = 0;
                _characterSetVariant = value;
            }
        }

        /// <summary>
        /// Returns the bitmap rows for one character, honouring the selected ISO 646 variant.
        /// </summary>
        /// <param name="fontValue">
        /// The character's position in the ROM, which for an ordinary character is its code.
        /// </param>
        /// <param name="fontNum">
        /// Which character set to take it from - 0 and 1 are character set 1, and they are the only
        /// ones a national variant can affect.
        /// </param>
        /// <returns>
        /// The glyph bit rows, or null when the ROM has no glyph at that position.
        /// </returns>
        /// <remarks>
        /// <para><b>Why the remap lives here and not in the parser</b></para>
        /// On a real TDV2200 the character generator holds the national glyphs elsewhere in the
        /// ROM and displays them AT the ISO 646 wire positions when a variant is selected. The host
        /// goes on sending 7-bit positions - a left square bracket for the Norwegian AE, and so on -
        /// so nothing upstream of the font knows a variant is in force. Doing the remap at the last
        /// moment keeps the buffer holding what the host actually sent, which is what makes a copy
        /// out of the screen come back as the host's own bytes.
        /// </remarks>
        public override ushort[]? GetFontBits(ushort fontValue, int fontNum)
        {
            // National variants only affect character set 1 (fontNum 0/1) at the ISO 646 positions.
            if (_characterSetVariant != 0 && fontNum == 0 && fontValue < 0x80)
            {
                // Glyphs that do not exist in the ROM are synthesized directly.
                if (_characterSetVariant == 2) // Swedish
                {
                    if (fontValue == 0x5C) return (ushort[])OUmlautUpperGlyph.Clone(); // Ö
                }
                else if (_characterSetVariant == 3) // German
                {
                    if (fontValue == 0x5C) return (ushort[])OUmlautUpperGlyph.Clone(); // Ö
                    if (fontValue == 0x7E) return (ushort[])SharpSGlyph.Clone();       // ß
                }

                int romIndex = RemapNationalGlyph(fontValue, _characterSetVariant);
                if (romIndex >= 0)
                    return base.GetFontBits((ushort)romIndex, fontNum);
            }

            return base.GetFontBits(fontValue, fontNum);
        }

        /// <summary>
        /// Maps an ISO 646 wire position to the ROM glyph index that holds the national character
        /// for the given variant. Returns -1 when the position is unchanged for that variant.
        /// ROM glyph indices below were confirmed from the TDV2200 font ROM (0x00-0x1F range).
        /// </summary>
        private static int RemapNationalGlyph(ushort fontValue, int variant)
        {
            switch (variant)
            {
                case 1: // Norwegian / Danish
                    switch (fontValue)
                    {
                        case 0x5B: return 0x05; // Æ
                        case 0x5C: return 0x06; // Ø
                        case 0x5D: return 0x02; // Å
                        case 0x7B: return 0x10; // æ
                        case 0x7C: return 0x1D; // ø
                        case 0x7D: return 0x16; // å
                        default: return -1;
                    }
                case 2: // Swedish (0x5C -> Ö handled by caller)
                    switch (fontValue)
                    {
                        case 0x5B: return 0x01; // Ä
                        case 0x5D: return 0x02; // Å
                        case 0x7B: return 0x11; // ä
                        case 0x7C: return 0x1C; // ö
                        case 0x7D: return 0x16; // å
                        default: return -1;
                    }
                case 3: // German (0x5C -> Ö, 0x7E -> ß handled by caller)
                    switch (fontValue)
                    {
                        case 0x5B: return 0x01; // Ä
                        case 0x5D: return 0x04; // Ü
                        case 0x7B: return 0x11; // ä
                        case 0x7C: return 0x1C; // ö
                        case 0x7D: return 0x0A; // ü
                        default: return -1;
                    }
                default:
                    return -1;
            }
        }

        // Uppercase Ö (O with umlaut). The TDV2200 ROM dump has no Ö glyph, so it is synthesized
        // in the same style as the ROM's national uppercase letters (Ä = 0x01, Ü = 0x04):
        // row 1 = umlaut dots, rows 3-9 = the letter body.
        private static readonly ushort[] OUmlautUpperGlyph = new ushort[]
        {
            0x0000, 0x0044, 0x0000, 0x007C, 0x0082, 0x0082, 0x0082, 0x0082, 0x0082, 0x007C,
            0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000
        };

        // German ß (sharp s). The TDV2200 ROM dump has no ß glyph, so it is synthesized here in
        // the ROM's single-stroke style: a tall left stem with two stacked bowls, the lower bowl
        // open on the right, and the stem descending below the baseline (the ß signature vs. a B).
        //   .XXXX...
        //   .X..X...
        //   .X..X...
        //   .XXX....   (waist)
        //   .X..X...
        //   .X..X...
        //   .X..X...
        //   .XXX....   (lower bowl, open right)
        //   .X......
        //   .X......   (descender)
        //   .X......
        private static readonly ushort[] SharpSGlyph = new ushort[]
        {
            0x0000, 0x0078, 0x0048, 0x0048, 0x0070, 0x0048, 0x0048, 0x0048, 0x0070, 0x0040,
            0x0040, 0x0040, 0x0000, 0x0000, 0x0000, 0x0000
        };
    }
}
