/*
 * Licensed to the Apache Software Foundation (ASF) under one
 * or more contributor license agreements.  See the NOTICE file
 * distributed with this work for additional information
 * regarding copyright ownership.  The ASF licenses this file
 * to you under the Apache License, Version 2.0 (the
 * "License"); you may not use this file except in compliance
 * with the License.  You may obtain a copy of the License at
 *
 *   http://www.apache.org/licenses/LICENSE-2.0
 *
 * Unless required by applicable law or agreed to in writing,
 * software distributed under the License is distributed on an
 * "AS IS" BASIS, WITHOUT WARRANTIES OR CONDITIONS OF ANY
 * KIND, either express or implied.  See the License for the
 * specific language governing permissions and limitations
 * under the License.
 */

namespace OpenEInvoice;

/// <summary>
/// ISO Quantity Codes
///
/// Official reference:
/// https://unece.org/trade/uncefact/cl-recommendations
/// (Rec 20)
///
/// See ee also
/// http://www.robert-kuhlemann.de/iso_masseinheiten.htm
///
/// Rec 21 source:
/// https://docs.peppol.eu/poacc/billing/3.0/codelist/UNECERec20/
/// (starting with X, length of 3)
/// </summary>
public enum QuantityCodes
{
    /// <summary>
    /// megajoule
    /// </summary>
    [EnumStringValue("3B")]
    _3B,

    /// <summary>
    /// part per million
    /// </summary>
    [EnumStringValue("59")]
    _59,
		
    /// <summary>
    /// batch
    /// </summary>
    [EnumStringValue("5B")]
    _5B,

    /// <summary>
    /// Bulk pack
    /// </summary>
    [EnumStringValue("AB")]
    AB,

    /// <summary>
    /// activity
    /// </summary>
    ACT,

    /// <summary>
    /// millisecond
    /// </summary>
    C26,

    /// <summary>
    /// One (piece)
    /// Abbreviation: Stk. (Stück, piece)
    ///
    /// Previously, PCE was also used. This has been removed.
    /// </summary>
    [EnumStringValue("C62", "PCE")]
    C62,

    /// <summary>
    /// degree Celsius
    /// </summary>
    CEL,

    /// <summary>
    /// centigram
    /// </summary>
    [EnumStringValue("CGM")]
    CGM,

    /// <summary>
    /// hundred leave; 100 leaves
    /// A unit of count defining the number of leaves, expressed in units of one hundred leaves.
    /// </summary>
    CLF,

    /// <summary>
    /// centilitre
    /// </summary>
    CLT,

    /// <summary>
    /// square centimetre
    /// </summary>
    CMK,

    /// <summary>
    /// cubic centimetre
    /// </summary>
    CMQ,

    /// <summary>
    /// hundred pack
    /// A unit of count defining the number of hundred-packs (hundred-pack: set of one hundred items packaged together).
    /// </summary>
    CNP,

    /// <summary>
    /// volt - ampere
    /// </summary>
    D46,

    /// <summary>
    /// Day
    /// Abbreviation: Tag(e) (day(s))
    /// </summary>
    DAY,

    /// <summary>
    /// decilitre
    /// </summary>
    DLT,

    /// <summary>
    /// square decimetre
    /// </summary>
    DMK,

    /// <summary>
    /// cubic decimetre
    /// </summary>
    DMQ,

    /// <summary>
    /// decimetre
    /// </summary>
    DMT,

    /// <summary>
    /// each: A unit of count defining the number of items regarded as separate units.
    /// </summary>
    EA,
		
    /// <summary>
    /// foot
    /// </summary>
    FOT,	

    /// <summary>
    /// gigajoule
    /// </summary>
    GV,

    /// <summary>
    /// Piece: A unit of count defining the number of pieces (piece: a single item, article or exemplar).
    /// </summary>
    /// <seealso cref="QuantityCodes.C62"/>
    H87,

    /// <summary>
    /// square hectometre
    /// Abbreviation: ha
    /// </summary>
    [EnumStringValue("H18", "HAR")]
    H18,

    /// <summary>
    /// hectolitre
    /// </summary>
    HLT,

    /// <summary>
    /// Hour
    /// Abbreviation: Std. (Stunde, hour)
    /// </summary>
    HUR,

    /// <summary>
    /// person
    /// A unit of count defining the number of persons.
    /// </summary>
    IE,
		
    /// <summary>
    /// hundred metre
    /// </summary>
    JPS,
		
    /// <summary>
    /// kilolitre
    /// </summary>
    K6,

    /// <summary>
    /// lux
    /// </summary>
    LUX,

    /// <summary>
    /// kilowatt demand
    /// A unit of measure defining the power load measured at predetermined intervals.
    /// </summary>
    K1,

    /// <summary>
    /// kilovolt ampere reactive hour
    /// A unit of measure defining the accumulated reactive energy equal to one kilovolt ampere of reactive power per hour.
    /// </summary>
    K3,

    /// <summary>
    /// standard acceleration of free fall
    /// </summary>
    K40,

    /// <summary>
    /// Kilogram
    /// Abbreviation:kg
    /// </summary>
    KGM,

    /// <summary>
    /// kilojoule
    /// </summary>
    KJO,

    /// <summary>
    /// kilovar
    /// Abbreviation:kVAR
    /// </summary>
    KVR,

    /// <summary>
    /// Hundred
    /// </summary>
    CEN,

    /// <summary>
    /// Centimetre
    /// Abbreviation:cm
    /// </summary>
    CMT,

    /// <summary>
    /// Kilometre
    /// Abbreviation: km (Rec20r13) for XRechnung
    /// </summary>
    [EnumStringValue("KMT", "KTM")]
    KMT,

    /// <summary>
    /// Kilowatt hour
    /// Abbreviation:kWh
    /// </summary>
    KWH,

    /// <summary>
    /// Kilowatt
    /// Abbreviation:kW
    /// </summary>
    KWT,

    /// <summary>
    /// pound
    /// </summary>
    LBR,

    /// <summary>
    /// length
    /// </summary>
    LN,

    /// <summary>
    /// Lump sum
    /// Abbreviation: pausch. (pauschal, lump sum)
    /// </summary>
    LS,

    /// <summary>
    /// Litre
    /// Abbreviation:l
    /// </summary>
    LTR,

    /// <summary>
    /// megavolt ampere reactive hour
    /// A unit of electrical reactive power defining the total amount of reactive power across a power system.
    /// </summary>
    MAH,

    /// <summary>
    /// megawatt
    /// A unit of power defining the rate of energy transferred or consumed when a current of 1000 amperes flows due to a potential of 1000 volts at unity power factor.
    /// </summary>
    MAW,

    /// <summary>
    /// millibar
    /// </summary>
    MBR,

    /// <summary>
    /// Minute
    /// Abbreviation:min
    /// </summary>
    MIN,

    /// <summary>
    /// Square millimetre
    /// Abbreviation:mm^2
    /// </summary>
    MMK,

    /// <summary>
    /// Millimetre
    /// Abbreviation:mm
    /// </summary>
    MMT,

    /// <summary>
    /// Square metre
    /// Abbreviation:m^2
    /// </summary>
    MTK,

    /// <summary>
    /// Cubic metre
    /// Abbreviation:m^3
    /// </summary>
    MTQ,

    /// <summary>
    /// Metre
    /// Abbreviation:m
    /// </summary>
    MTR,

    /// <summary>
    /// Megawatt hour (1000 kW.h)
    /// Abbreviation:MWh
    /// </summary>
    MWH,

    /// <summary>
    /// Square Metre Day
    /// </summary>
    MKD,

    /// <summary>
    /// Square Metre Month
    /// </summary>
    MKM,

    /// <summary>
    /// Square Metre Week
    /// </summary>
    MKW,

    /// <summary>
    /// cubic millimetre
    /// </summary>
    MMQ,

    /// <summary>
    /// Cubic Metre Day
    /// </summary>
    MQD,

    /// <summary>
    /// cubic metre per hour
    /// </summary>
    MQH,

    /// <summary>
    /// Cubic Metre Month
    /// </summary>
    MQM,

    /// <summary>
    /// cubic metre per second
    /// </summary>
    MQS,

    /// <summary>
    /// Cubic Metre Week
    /// </summary>
    MQW,

    /// <summary>
    /// Number of articles
    /// Abbreviation: Anz. (Anzahl, number)
    /// </summary>
    NAR,

    /// <summary>
    /// number of packs
    /// A unit of count defining the number of packs (pack: a collection of objects packaged together).
    /// </summary>
    NMP,

    /// <summary>
    /// Percent
    /// Abbreviation:%
    /// </summary>
    P1,

    /// <summary>
    /// Pair
    /// </summary>
    /// <remarks>
    /// A unit of count defining the number of pairs (pair: item described by two's).
    ///
    /// Previously, NPR was used to indicate pairs. This has been removed.
    /// </remarks>
    [EnumStringValue("PR")]
    PR,

    /// <summary>
    /// Set
    /// Abbreviation:Set(s)
    /// </summary>
    SET,

    /// <summary>
    /// Tonne (metric)
    /// Abbreviation: t
    /// </summary>
    TNE,

    /// <summary>
    /// Week
    /// Abbreviation: Woche(n) (week(s))
    /// </summary>
    WEE,

    /// <summary>
    /// Month
    /// Abbreviation: Monat(e) (month(s))
    /// </summary>
    MON,

    /// <summary>
    /// Year
    /// Abbreviation: Jahr(e) (year(s))
    /// </summary>
    ANN,

    /// <summary>
    /// Quarter (of a year)
    /// Abbreviation: Quartal(e) (quarter(s))
    /// </summary>
    QAN,
		
    /// <summary>
    /// ream
    /// </summary>
    RM,

    /// <summary>
    /// Half year
    /// Abbreviation: Halbjahr(e) (half year(s))
    /// </summary>
    SAN,

    /// <summary>
    /// Second
    /// Abbreviation: Sekunde(n) (second(s))
    /// </summary>
    SEC,

    /// <summary>
    /// Ten pack
    /// </summary>
    TP,

    /// <summary>
    /// Bundle
    /// Abbreviation: Bund (bundle)
    /// </summary>
    XBE,

    /// <summary>
    /// Bottle
    /// Abbreviation: Fl (Flasche, bottle)
    /// Previously, BO was also used. This has been removed.
    /// </summary>
    /// <remarks>
    /// Bottle, non-protected, cylindrical
    /// A narrow-necked cylindrical shaped vessel without external protective packing material
    /// </remarks>
    [EnumStringValue("XBO", "BO")]
    XBO,

    /// <summary>
    /// Carton
    /// Abbreviation: Kt (Karton, carton)
    /// Previously, CT was also used. This has been removed.
    /// </summary>
    [EnumStringValue("XCT", "CT")]
    XCT,

    /// <summary>
    /// Pallet
    /// Abbreviation: Pal (Palette, pallet)
    /// Previously, PX was also used. This has been removed.
    /// </summary>
    /// <remarks>
    /// Platform or open-ended box, usually made of wood, on which goods are retained for ease of mechanical handling during transport and storage.
    /// </remarks>
    [EnumStringValue("XPX", "PX")]
    XPX,

    /// <summary>
    /// Rod
    /// Abbreviation: Stg (Stange, rod)
    /// </summary>
    XRD,

    /// <summary>
    /// Crate or rack that holds several bottles securely
    /// Bottlecrate / bottlerack
    /// Previously, BC was also used. This has been removed.
    /// </summary>
    [EnumStringValue("XBC", "BC")]
    XBC,

    /// <summary>
    /// Board
    /// Abbreviation: Tf (Tafel, board)
    /// </summary>
    XBD,

    /// <summary>
    /// Thousand pieces
    /// Abbreviation: Tsd (Tausend, thousand)
    /// </summary>
    /// <remarks>
    /// A unit of count defining the number of pieces in multiples of 1000 (piece: a single item, article or exemplar).
    /// </remarks>
    T3,

    /// <summary>
    /// Package
    /// </summary>
    /// <remarks>
    /// Standard packaging unit
    /// </remarks>
    XPK,

    /// <summary>
    /// Are
    /// Abbreviation: a
    /// </summary>
    /// <remarks>
    /// 100 m^2
    /// </remarks>
    FF,

    /// <summary>
    /// Roll
    /// </summary>
    XRO,

    /// <summary>
    /// Tin
    /// </summary>
    XTN,

    /// <summary>
    /// Canister
    /// </summary>
    XCI,

    /// <summary>
    /// Tube
    /// </summary>
    XTU,

    /// <summary>
    /// Bag
    /// </summary>
    XBG,

    /// <summary>
    /// Sheet (of paper)
    /// </summary>
    XST,

    /// <summary>
    /// Sack
    /// </summary>
    XSA,

    /// <summary>
    /// Barrel
    /// </summary>
    XBA,

    /// <summary>
    /// Bucket
    /// </summary>
    XBJ,

    /// <summary>
    /// Gram
    /// </summary>
    GRM,

    /// <summary>
    /// Kit
    /// </summary>
    KT,

    /// <summary>
    /// Piece
    /// A loose or unpacked article.
    /// </summary>
    XPP,

    /// <summary>
    /// Box
    /// </summary>
    XBX,

    /// <summary>
    /// Drum
    /// </summary>
    XDR,

    /// <summary>
    /// Crate
    /// </summary>
    XCR,

    /// <summary>
    /// Cup
    /// </summary>
    XCU,

    /// <summary>
    /// Block
    /// </summary>
    [EnumStringValue("XOK", "D64")]
    XOK,

    /// <summary>
    ///  Tray
    /// </summary>
    XPU,

    /// <summary>
    /// Chest
    /// </summary>
    XCH,

    /// <summary>
    /// Basket
    /// </summary>
    XBK,

    /// <summary>
    /// Mat
    /// </summary>
    XMT,

    /// <summary>
    /// decitonne (100 kg; German: Zentner)
    /// </summary>
    DTN,

    /// <summary>
    /// Portion
    /// </summary>
    /// <remarks>
    /// A quantity of allowance of food allotted to, or enough for, one person.
    /// </remarks>
    PTN,

    /// <summary>
    /// microcurie
    /// Abbreviation:µCi
    /// </summary>
    M5,

    /// <summary>
    /// microlitre
    /// Abbreviation:µl
    /// </summary>
    [EnumStringValue("4G")]
    _4G,

    /// <summary>
    /// megabecquerel
    /// Abbreviation:MBq
    /// </summary>
    [EnumStringValue("4N")]
    _4N,

    /// <summary>
    /// microgram
    /// Abbreviation:µg
    /// </summary>
    MC,

    /// <summary>
    /// micromole
    /// Abbreviation:µmol
    /// </summary>
    FH,

    /// <summary>
    /// becquerel
    /// Abbreviation:Bq
    /// </summary>
    BQL,

    /// <summary>
    /// curie
    /// Abbreviation:Ci
    /// </summary>
    CUR,

    /// <summary>
    /// millicurie
    /// Abbreviation:mCi
    /// </summary>
    MCU,

    /// <summary>
    /// milligram
    /// Abbreviation:mg
    /// </summary>
    MGM,

    /// <summary>
    /// millilitre
    /// Abbreviation:ml
    /// </summary>
    MLT,

    /// <summary>
    /// nanomole
    /// Abbreviation:nmol
    /// </summary>
    Z9,

    /// <summary>
    /// Packet
    /// </summary>
    XPA,

    /// <summary>
    /// Service
    /// </summary>
    /// <remarks>
    /// Services offered with no time frame specified
    /// </remarks>
    E48,

    /// <summary>
    /// page - hardcopy
    /// </summary>
    QB,

    /// <summary>
    /// page
    /// </summary>
    ZP,

    /// <summary>
    /// Mutually Defined
    /// </summary>
    ZZ,

    /// <summary>
    /// Metric Carat
    /// </summary>
    /// <remarks>
    /// Unit for the mass of gemstones. Abbreviation Kt or ct (not a statutory unit symbol)
    /// </remarks>
    CTM,

    /// <summary>
    /// Ampoule, non-protected
    /// </summary>
    XAM,

    /// <summary>
    /// Ampoule, protected
    /// </summary>
    XAP,

    /// <summary>
    /// Balloon, non-protected
    /// </summary>
    XBF,

    /// <summary>
    /// Can, rectangular
    /// </summary>
    XCA,

    /// <summary>
    /// Cask
    /// </summary>
    XCK,

    /// <summary>
    /// Cartridge
    /// Package containing a charge such as propelling explosive for firearms or ink toner for a printer.
    /// </summary>
    XCQ,

    /// <summary>
    /// Case
    /// </summary>
    XCS,

    /// <summary>
    /// Can, cylindrical
    /// </summary>
    XCX,

    /// <summary>
    /// Flask
    /// </summary>
    XFL,

    /// <summary>
    /// Receptacle, glass
    /// Containment vessel made of glass for retaining substances or articles.
    /// </summary>
    XGR,

    /// <summary>
    /// Unpacked or unpackaged
    /// </summary>
    XNE,

    /// <summary>
    /// Container, outer
    /// A type of containment box that serves as the outer shipping container, not otherwise specified as transport equipment.
    /// </summary>
    XOU,
		
    /// <summary>
    /// Pouch
    /// </summary>
    XPO,

    /// <summary>
    /// Pot
    /// </summary>
    XPT,

    /// <summary>
    /// Spool
    /// </summary>
    XSO,
		
    /// <summary>
    /// Bag, plastics film 
    /// </summary>
    XXD,
        
    /// <summary>
    /// Pallet, wooden
    /// </summary>
    X8A,

    /// <summary>
    /// Crate, multiple layer, cardboard
    /// </summary>
    XDC,

    /// <summary>
    /// Cage, roll
    /// </summary>
    XCW,

    /// <summary>
    /// Sack, multi-wall
    /// </summary>
    XMS,
		
    /// <summary>
    /// Unit
    /// </summary>
    XUN,

    /// <summary>
    /// inch
    /// </summary>
    INH,

    /// <summary>
    /// square inch
    /// </summary>
    INK,

    /// <summary>
    /// cubic inch
    /// </summary>
    INQ,

    /// <summary>
    /// bar [unit of pressure]
    /// </summary>
    BAR,

    /// <summary>
    /// gigawatt hour
    /// </summary>
    GWH,

    /// <summary>
    /// Container, not otherwise specified as transport equipment
    /// </summary>
    XCN,

    /// <summary>
    /// Cylinder
    /// </summary>
    XCY,

    /// <summary>
    /// Coil
    /// </summary>
    XCL,

    /// <summary>
    /// Envelope
    /// </summary>
    XEN,

    /// <summary>
    /// Jar
    /// </summary>
    XJR,

    /// <summary>
    /// Keg
    /// </summary>
    XKG,

    /// <summary>
    /// Pail
    /// </summary>
    XPL,

    /// <summary>
    /// Reel
    /// </summary>
    XRL,

    /// <summary>
    /// Sachet
    /// </summary>
    XSH,

    /// <summary>
    /// Vat
    /// </summary>
    XVA,

    /// <summary>
    /// Vial
    /// </summary>
    XVI,

    /// <summary>
    /// ton-force (US short)
    /// </summary>
    L94,

    /// <summary>
    /// stere
    /// A unit of volume for stacked firewood: one cubic metre of stacked logs including the air gaps (German: Ster, Raummeter).
    /// </summary>
    G26,

    /// <summary>
    /// cord (128 ft3)
    /// A unit of volume for stacked firewood: 128 cubic feet (approximately 3.62 cubic metres).
    /// </summary>
    M68,

    // remaining codes of UN/ECE Recommendation 20 rev. 11e (including Recommendation 21), as listed by Peppol
    /// <summary>
    /// group
    /// </summary>
    [EnumStringValue("10")]
    _10,

    /// <summary>
    /// outfit
    /// </summary>
    [EnumStringValue("11")]
    _11,

    /// <summary>
    /// ration
    /// </summary>
    [EnumStringValue("13")]
    _13,

    /// <summary>
    /// shot
    /// </summary>
    [EnumStringValue("14")]
    _14,

    /// <summary>
    /// stick, military
    /// </summary>
    [EnumStringValue("15")]
    _15,

    /// <summary>
    /// twenty foot container
    /// </summary>
    [EnumStringValue("20")]
    _20,

    /// <summary>
    /// forty foot container
    /// </summary>
    [EnumStringValue("21")]
    _21,

    /// <summary>
    /// decilitre per gram
    /// </summary>
    [EnumStringValue("22")]
    _22,

    /// <summary>
    /// gram per cubic centimetre
    /// </summary>
    [EnumStringValue("23")]
    _23,

    /// <summary>
    /// theoretical pound
    /// </summary>
    [EnumStringValue("24")]
    _24,

    /// <summary>
    /// gram per square centimetre
    /// </summary>
    [EnumStringValue("25")]
    _25,

    /// <summary>
    /// theoretical ton
    /// </summary>
    [EnumStringValue("27")]
    _27,

    /// <summary>
    /// kilogram per square metre
    /// </summary>
    [EnumStringValue("28")]
    _28,

    /// <summary>
    /// kilopascal square metre per gram
    /// </summary>
    [EnumStringValue("33")]
    _33,

    /// <summary>
    /// kilopascal per millimetre
    /// </summary>
    [EnumStringValue("34")]
    _34,

    /// <summary>
    /// millilitre per square centimetre second
    /// </summary>
    [EnumStringValue("35")]
    _35,

    /// <summary>
    /// ounce per square foot
    /// </summary>
    [EnumStringValue("37")]
    _37,

    /// <summary>
    /// ounce per square foot per 0,01inch
    /// </summary>
    [EnumStringValue("38")]
    _38,

    /// <summary>
    /// millilitre per second
    /// </summary>
    [EnumStringValue("40")]
    _40,

    /// <summary>
    /// millilitre per minute
    /// </summary>
    [EnumStringValue("41")]
    _41,

    /// <summary>
    /// sitas
    /// </summary>
    [EnumStringValue("56")]
    _56,

    /// <summary>
    /// mesh
    /// </summary>
    [EnumStringValue("57")]
    _57,

    /// <summary>
    /// net kilogram
    /// </summary>
    [EnumStringValue("58")]
    _58,

    /// <summary>
    /// percent weight
    /// </summary>
    [EnumStringValue("60")]
    _60,

    /// <summary>
    /// part per billion (US)
    /// </summary>
    [EnumStringValue("61")]
    _61,

    /// <summary>
    /// millipascal
    /// </summary>
    [EnumStringValue("74")]
    _74,

    /// <summary>
    /// milli-inch
    /// </summary>
    [EnumStringValue("77")]
    _77,

    /// <summary>
    /// pound per square inch absolute
    /// </summary>
    [EnumStringValue("80")]
    _80,

    /// <summary>
    /// henry
    /// </summary>
    [EnumStringValue("81")]
    _81,

    /// <summary>
    /// foot pound-force
    /// </summary>
    [EnumStringValue("85")]
    _85,

    /// <summary>
    /// pound per cubic foot
    /// </summary>
    [EnumStringValue("87")]
    _87,

    /// <summary>
    /// poise
    /// </summary>
    [EnumStringValue("89")]
    _89,

    /// <summary>
    /// stokes
    /// </summary>
    [EnumStringValue("91")]
    _91,

    /// <summary>
    /// fixed rate
    /// </summary>
    [EnumStringValue("1I")]
    _1I,

    /// <summary>
    /// radian per second
    /// </summary>
    [EnumStringValue("2A")]
    _2A,

    /// <summary>
    /// radian per second squared
    /// </summary>
    [EnumStringValue("2B")]
    _2B,

    /// <summary>
    /// roentgen
    /// </summary>
    [EnumStringValue("2C")]
    _2C,

    /// <summary>
    /// volt AC
    /// </summary>
    [EnumStringValue("2G")]
    _2G,

    /// <summary>
    /// volt DC
    /// </summary>
    [EnumStringValue("2H")]
    _2H,

    /// <summary>
    /// British thermal unit (international table) per hour
    /// </summary>
    [EnumStringValue("2I")]
    _2I,

    /// <summary>
    /// cubic centimetre per second
    /// </summary>
    [EnumStringValue("2J")]
    _2J,

    /// <summary>
    /// cubic foot per hour
    /// </summary>
    [EnumStringValue("2K")]
    _2K,

    /// <summary>
    /// cubic foot per minute
    /// </summary>
    [EnumStringValue("2L")]
    _2L,

    /// <summary>
    /// centimetre per second
    /// </summary>
    [EnumStringValue("2M")]
    _2M,

    /// <summary>
    /// decibel
    /// </summary>
    [EnumStringValue("2N")]
    _2N,

    /// <summary>
    /// kilobyte
    /// </summary>
    [EnumStringValue("2P")]
    _2P,

    /// <summary>
    /// kilobecquerel
    /// </summary>
    [EnumStringValue("2Q")]
    _2Q,

    /// <summary>
    /// kilocurie
    /// </summary>
    [EnumStringValue("2R")]
    _2R,

    /// <summary>
    /// megagram
    /// </summary>
    [EnumStringValue("2U")]
    _2U,

    /// <summary>
    /// metre per minute
    /// </summary>
    [EnumStringValue("2X")]
    _2X,

    /// <summary>
    /// milliroentgen
    /// </summary>
    [EnumStringValue("2Y")]
    _2Y,

    /// <summary>
    /// millivolt
    /// </summary>
    [EnumStringValue("2Z")]
    _2Z,

    /// <summary>
    /// manmonth
    /// </summary>
    [EnumStringValue("3C")]
    _3C,

    /// <summary>
    /// centistokes
    /// </summary>
    [EnumStringValue("4C")]
    _4C,

    /// <summary>
    /// micrometre (micron)
    /// </summary>
    [EnumStringValue("4H")]
    _4H,

    /// <summary>
    /// milliampere
    /// </summary>
    [EnumStringValue("4K")]
    _4K,

    /// <summary>
    /// megabyte
    /// </summary>
    [EnumStringValue("4L")]
    _4L,

    /// <summary>
    /// milligram per hour
    /// </summary>
    [EnumStringValue("4M")]
    _4M,

    /// <summary>
    /// microfarad
    /// </summary>
    [EnumStringValue("4O")]
    _4O,

    /// <summary>
    /// newton per metre
    /// </summary>
    [EnumStringValue("4P")]
    _4P,

    /// <summary>
    /// ounce inch
    /// </summary>
    [EnumStringValue("4Q")]
    _4Q,

    /// <summary>
    /// ounce foot
    /// </summary>
    [EnumStringValue("4R")]
    _4R,

    /// <summary>
    /// picofarad
    /// </summary>
    [EnumStringValue("4T")]
    _4T,

    /// <summary>
    /// pound per hour
    /// </summary>
    [EnumStringValue("4U")]
    _4U,

    /// <summary>
    /// ton (US) per hour
    /// </summary>
    [EnumStringValue("4W")]
    _4W,

    /// <summary>
    /// kilolitre per hour
    /// </summary>
    [EnumStringValue("4X")]
    _4X,

    /// <summary>
    /// barrel (US) per minute
    /// </summary>
    [EnumStringValue("5A")]
    _5A,

    /// <summary>
    /// MMSCF/day
    /// </summary>
    [EnumStringValue("5E")]
    _5E,

    /// <summary>
    /// hydraulic horse power
    /// </summary>
    [EnumStringValue("5J")]
    _5J,

    /// <summary>
    /// ampere square metre per joule second
    /// </summary>
    A10,

    /// <summary>
    /// angstrom
    /// </summary>
    A11,

    /// <summary>
    /// astronomical unit
    /// </summary>
    A12,

    /// <summary>
    /// attojoule
    /// </summary>
    A13,

    /// <summary>
    /// barn
    /// </summary>
    A14,

    /// <summary>
    /// barn per electronvolt
    /// </summary>
    A15,

    /// <summary>
    /// barn per steradian electronvolt
    /// </summary>
    A16,

    /// <summary>
    /// barn per steradian
    /// </summary>
    A17,

    /// <summary>
    /// becquerel per kilogram
    /// </summary>
    A18,

    /// <summary>
    /// becquerel per cubic metre
    /// </summary>
    A19,

    /// <summary>
    /// ampere per centimetre
    /// </summary>
    A2,

    /// <summary>
    /// British thermal unit (international table) per second square foot degree Rankine
    /// </summary>
    A20,

    /// <summary>
    /// British thermal unit (international table) per pound degree Rankine
    /// </summary>
    A21,

    /// <summary>
    /// British thermal unit (international table) per second foot degree Rankine
    /// </summary>
    A22,

    /// <summary>
    /// British thermal unit (international table) per hour square foot degree Rankine
    /// </summary>
    A23,

    /// <summary>
    /// candela per square metre
    /// </summary>
    A24,

    /// <summary>
    /// coulomb metre
    /// </summary>
    A26,

    /// <summary>
    /// coulomb metre squared per volt
    /// </summary>
    A27,

    /// <summary>
    /// coulomb per cubic centimetre
    /// </summary>
    A28,

    /// <summary>
    /// coulomb per cubic metre
    /// </summary>
    A29,

    /// <summary>
    /// ampere per millimetre
    /// </summary>
    A3,

    /// <summary>
    /// coulomb per cubic millimetre
    /// </summary>
    A30,

    /// <summary>
    /// coulomb per kilogram second
    /// </summary>
    A31,

    /// <summary>
    /// coulomb per mole
    /// </summary>
    A32,

    /// <summary>
    /// coulomb per square centimetre
    /// </summary>
    A33,

    /// <summary>
    /// coulomb per square metre
    /// </summary>
    A34,

    /// <summary>
    /// coulomb per square millimetre
    /// </summary>
    A35,

    /// <summary>
    /// cubic centimetre per mole
    /// </summary>
    A36,

    /// <summary>
    /// cubic decimetre per mole
    /// </summary>
    A37,

    /// <summary>
    /// cubic metre per coulomb
    /// </summary>
    A38,

    /// <summary>
    /// cubic metre per kilogram
    /// </summary>
    A39,

    /// <summary>
    /// ampere per square centimetre
    /// </summary>
    A4,

    /// <summary>
    /// cubic metre per mole
    /// </summary>
    A40,

    /// <summary>
    /// ampere per square metre
    /// </summary>
    A41,

    /// <summary>
    /// curie per kilogram
    /// </summary>
    A42,

    /// <summary>
    /// deadweight tonnage
    /// </summary>
    A43,

    /// <summary>
    /// decalitre
    /// </summary>
    A44,

    /// <summary>
    /// decametre
    /// </summary>
    A45,

    /// <summary>
    /// decitex
    /// </summary>
    A47,

    /// <summary>
    /// degree Rankine
    /// </summary>
    A48,

    /// <summary>
    /// denier
    /// </summary>
    A49,

    /// <summary>
    /// ampere square metre
    /// </summary>
    A5,

    /// <summary>
    /// electronvolt
    /// </summary>
    A53,

    /// <summary>
    /// electronvolt per metre
    /// </summary>
    A54,

    /// <summary>
    /// electronvolt square metre
    /// </summary>
    A55,

    /// <summary>
    /// electronvolt square metre per kilogram
    /// </summary>
    A56,

    /// <summary>
    /// 8-part cloud cover
    /// </summary>
    A59,

    /// <summary>
    /// ampere per square metre kelvin squared
    /// </summary>
    A6,

    /// <summary>
    /// exajoule
    /// </summary>
    A68,

    /// <summary>
    /// farad per metre
    /// </summary>
    A69,

    /// <summary>
    /// ampere per square millimetre
    /// </summary>
    A7,

    /// <summary>
    /// femtojoule
    /// </summary>
    A70,

    /// <summary>
    /// femtometre
    /// </summary>
    A71,

    /// <summary>
    /// foot per second squared
    /// </summary>
    A73,

    /// <summary>
    /// foot pound-force per second
    /// </summary>
    A74,

    /// <summary>
    /// freight ton
    /// </summary>
    A75,

    /// <summary>
    /// gal
    /// </summary>
    A76,

    /// <summary>
    /// ampere second
    /// </summary>
    A8,

    /// <summary>
    /// gigacoulomb per cubic metre
    /// </summary>
    A84,

    /// <summary>
    /// gigaelectronvolt
    /// </summary>
    A85,

    /// <summary>
    /// gigahertz
    /// </summary>
    A86,

    /// <summary>
    /// gigaohm
    /// </summary>
    A87,

    /// <summary>
    /// gigaohm metre
    /// </summary>
    A88,

    /// <summary>
    /// gigapascal
    /// </summary>
    A89,

    /// <summary>
    /// rate
    /// </summary>
    A9,

    /// <summary>
    /// gigawatt
    /// </summary>
    A90,

    /// <summary>
    /// gon
    /// </summary>
    A91,

    /// <summary>
    /// gram per cubic metre
    /// </summary>
    A93,

    /// <summary>
    /// gram per mole
    /// </summary>
    A94,

    /// <summary>
    /// gray
    /// </summary>
    A95,

    /// <summary>
    /// gray per second
    /// </summary>
    A96,

    /// <summary>
    /// hectopascal
    /// </summary>
    A97,

    /// <summary>
    /// henry per metre
    /// </summary>
    A98,

    /// <summary>
    /// bit
    /// </summary>
    A99,

    /// <summary>
    /// ball
    /// </summary>
    AA,

    /// <summary>
    /// acre
    /// </summary>
    ACR,

    /// <summary>
    /// byte
    /// </summary>
    AD,

    /// <summary>
    /// ampere per metre
    /// </summary>
    AE,

    /// <summary>
    /// additional minute
    /// </summary>
    AH,

    /// <summary>
    /// average minute per call
    /// </summary>
    AI,

    /// <summary>
    /// fathom
    /// </summary>
    AK,

    /// <summary>
    /// access line
    /// </summary>
    AL,

    /// <summary>
    /// ampere hour
    /// </summary>
    AMH,

    /// <summary>
    /// ampere
    /// </summary>
    AMP,

    /// <summary>
    /// troy ounce or apothecary ounce
    /// </summary>
    APZ,

    /// <summary>
    /// anti-hemophilic factor (AHF) unit
    /// </summary>
    AQ,

    /// <summary>
    /// assortment
    /// </summary>
    AS,

    /// <summary>
    /// alcoholic strength by mass
    /// </summary>
    ASM,

    /// <summary>
    /// alcoholic strength by volume
    /// </summary>
    ASU,

    /// <summary>
    /// standard atmosphere
    /// </summary>
    ATM,

    /// <summary>
    /// american wire gauge
    /// </summary>
    AWG,

    /// <summary>
    /// assembly
    /// </summary>
    AY,

    /// <summary>
    /// British thermal unit (international table) per pound
    /// </summary>
    AZ,

    /// <summary>
    /// barrel (US) per day
    /// </summary>
    B1,

    /// <summary>
    /// bit per second
    /// </summary>
    B10,

    /// <summary>
    /// joule per kilogram kelvin
    /// </summary>
    B11,

    /// <summary>
    /// joule per metre
    /// </summary>
    B12,

    /// <summary>
    /// joule per square metre
    /// </summary>
    B13,

    /// <summary>
    /// joule per metre to the fourth power
    /// </summary>
    B14,

    /// <summary>
    /// joule per mole
    /// </summary>
    B15,

    /// <summary>
    /// joule per mole kelvin
    /// </summary>
    B16,

    /// <summary>
    /// credit
    /// </summary>
    B17,

    /// <summary>
    /// joule second
    /// </summary>
    B18,

    /// <summary>
    /// digit
    /// </summary>
    B19,

    /// <summary>
    /// joule square metre per kilogram
    /// </summary>
    B20,

    /// <summary>
    /// kelvin per watt
    /// </summary>
    B21,

    /// <summary>
    /// kiloampere
    /// </summary>
    B22,

    /// <summary>
    /// kiloampere per square metre
    /// </summary>
    B23,

    /// <summary>
    /// kiloampere per metre
    /// </summary>
    B24,

    /// <summary>
    /// kilobecquerel per kilogram
    /// </summary>
    B25,

    /// <summary>
    /// kilocoulomb
    /// </summary>
    B26,

    /// <summary>
    /// kilocoulomb per cubic metre
    /// </summary>
    B27,

    /// <summary>
    /// kilocoulomb per square metre
    /// </summary>
    B28,

    /// <summary>
    /// kiloelectronvolt
    /// </summary>
    B29,

    /// <summary>
    /// batting pound
    /// </summary>
    B3,

    /// <summary>
    /// gibibit
    /// </summary>
    B30,

    /// <summary>
    /// kilogram metre per second
    /// </summary>
    B31,

    /// <summary>
    /// kilogram metre squared
    /// </summary>
    B32,

    /// <summary>
    /// kilogram metre squared per second
    /// </summary>
    B33,

    /// <summary>
    /// kilogram per cubic decimetre
    /// </summary>
    B34,

    /// <summary>
    /// kilogram per litre
    /// </summary>
    B35,

    /// <summary>
    /// barrel, imperial
    /// </summary>
    B4,

    /// <summary>
    /// kilojoule per kelvin
    /// </summary>
    B41,

    /// <summary>
    /// kilojoule per kilogram
    /// </summary>
    B42,

    /// <summary>
    /// kilojoule per kilogram kelvin
    /// </summary>
    B43,

    /// <summary>
    /// kilojoule per mole
    /// </summary>
    B44,

    /// <summary>
    /// kilomole
    /// </summary>
    B45,

    /// <summary>
    /// kilomole per cubic metre
    /// </summary>
    B46,

    /// <summary>
    /// kilonewton
    /// </summary>
    B47,

    /// <summary>
    /// kilonewton metre
    /// </summary>
    B48,

    /// <summary>
    /// kiloohm
    /// </summary>
    B49,

    /// <summary>
    /// kiloohm metre
    /// </summary>
    B50,

    /// <summary>
    /// kilosecond
    /// </summary>
    B52,

    /// <summary>
    /// kilosiemens
    /// </summary>
    B53,

    /// <summary>
    /// kilosiemens per metre
    /// </summary>
    B54,

    /// <summary>
    /// kilovolt per metre
    /// </summary>
    B55,

    /// <summary>
    /// kiloweber per metre
    /// </summary>
    B56,

    /// <summary>
    /// light year
    /// </summary>
    B57,

    /// <summary>
    /// litre per mole
    /// </summary>
    B58,

    /// <summary>
    /// lumen hour
    /// </summary>
    B59,

    /// <summary>
    /// lumen per square metre
    /// </summary>
    B60,

    /// <summary>
    /// lumen per watt
    /// </summary>
    B61,

    /// <summary>
    /// lumen second
    /// </summary>
    B62,

    /// <summary>
    /// lux hour
    /// </summary>
    B63,

    /// <summary>
    /// lux second
    /// </summary>
    B64,

    /// <summary>
    /// megaampere per square metre
    /// </summary>
    B66,

    /// <summary>
    /// megabecquerel per kilogram
    /// </summary>
    B67,

    /// <summary>
    /// gigabit
    /// </summary>
    B68,

    /// <summary>
    /// megacoulomb per cubic metre
    /// </summary>
    B69,

    /// <summary>
    /// cycle
    /// </summary>
    B7,

    /// <summary>
    /// megacoulomb per square metre
    /// </summary>
    B70,

    /// <summary>
    /// megaelectronvolt
    /// </summary>
    B71,

    /// <summary>
    /// megagram per cubic metre
    /// </summary>
    B72,

    /// <summary>
    /// meganewton
    /// </summary>
    B73,

    /// <summary>
    /// meganewton metre
    /// </summary>
    B74,

    /// <summary>
    /// megaohm
    /// </summary>
    B75,

    /// <summary>
    /// megaohm metre
    /// </summary>
    B76,

    /// <summary>
    /// megasiemens per metre
    /// </summary>
    B77,

    /// <summary>
    /// megavolt
    /// </summary>
    B78,

    /// <summary>
    /// megavolt per metre
    /// </summary>
    B79,

    /// <summary>
    /// joule per cubic metre
    /// </summary>
    B8,

    /// <summary>
    /// gigabit per second
    /// </summary>
    B80,

    /// <summary>
    /// reciprocal metre squared reciprocal second
    /// </summary>
    B81,

    /// <summary>
    /// inch per linear foot
    /// </summary>
    B82,

    /// <summary>
    /// metre to the fourth power
    /// </summary>
    B83,

    /// <summary>
    /// microampere
    /// </summary>
    B84,

    /// <summary>
    /// microbar
    /// </summary>
    B85,

    /// <summary>
    /// microcoulomb
    /// </summary>
    B86,

    /// <summary>
    /// microcoulomb per cubic metre
    /// </summary>
    B87,

    /// <summary>
    /// microcoulomb per square metre
    /// </summary>
    B88,

    /// <summary>
    /// microfarad per metre
    /// </summary>
    B89,

    /// <summary>
    /// microhenry
    /// </summary>
    B90,

    /// <summary>
    /// microhenry per metre
    /// </summary>
    B91,

    /// <summary>
    /// micronewton
    /// </summary>
    B92,

    /// <summary>
    /// micronewton metre
    /// </summary>
    B93,

    /// <summary>
    /// microohm
    /// </summary>
    B94,

    /// <summary>
    /// microohm metre
    /// </summary>
    B95,

    /// <summary>
    /// micropascal
    /// </summary>
    B96,

    /// <summary>
    /// microradian
    /// </summary>
    B97,

    /// <summary>
    /// microsecond
    /// </summary>
    B98,

    /// <summary>
    /// microsiemens
    /// </summary>
    B99,

    /// <summary>
    /// base box
    /// </summary>
    BB,

    /// <summary>
    /// board foot
    /// </summary>
    BFT,

    /// <summary>
    /// brake horse power
    /// </summary>
    BHP,

    /// <summary>
    /// billion (EUR)
    /// </summary>
    BIL,

    /// <summary>
    /// dry barrel (US)
    /// </summary>
    BLD,

    /// <summary>
    /// barrel (US)
    /// </summary>
    BLL,

    /// <summary>
    /// hundred board foot
    /// </summary>
    BP,

    /// <summary>
    /// beats per minute
    /// </summary>
    BPM,

    /// <summary>
    /// British thermal unit (international table)
    /// </summary>
    BTU,

    /// <summary>
    /// bushel (US)
    /// </summary>
    BUA,

    /// <summary>
    /// bushel (UK)
    /// </summary>
    BUI,

    /// <summary>
    /// call
    /// </summary>
    C0,

    /// <summary>
    /// millifarad
    /// </summary>
    C10,

    /// <summary>
    /// milligal
    /// </summary>
    C11,

    /// <summary>
    /// milligram per metre
    /// </summary>
    C12,

    /// <summary>
    /// milligray
    /// </summary>
    C13,

    /// <summary>
    /// millihenry
    /// </summary>
    C14,

    /// <summary>
    /// millijoule
    /// </summary>
    C15,

    /// <summary>
    /// millimetre per second
    /// </summary>
    C16,

    /// <summary>
    /// millimetre squared per second
    /// </summary>
    C17,

    /// <summary>
    /// millimole
    /// </summary>
    C18,

    /// <summary>
    /// mole per kilogram
    /// </summary>
    C19,

    /// <summary>
    /// millinewton
    /// </summary>
    C20,

    /// <summary>
    /// kibibit
    /// </summary>
    C21,

    /// <summary>
    /// millinewton per metre
    /// </summary>
    C22,

    /// <summary>
    /// milliohm metre
    /// </summary>
    C23,

    /// <summary>
    /// millipascal second
    /// </summary>
    C24,

    /// <summary>
    /// milliradian
    /// </summary>
    C25,

    /// <summary>
    /// millisiemens
    /// </summary>
    C27,

    /// <summary>
    /// millisievert
    /// </summary>
    C28,

    /// <summary>
    /// millitesla
    /// </summary>
    C29,

    /// <summary>
    /// microvolt per metre
    /// </summary>
    C3,

    /// <summary>
    /// millivolt per metre
    /// </summary>
    C30,

    /// <summary>
    /// milliwatt
    /// </summary>
    C31,

    /// <summary>
    /// milliwatt per square metre
    /// </summary>
    C32,

    /// <summary>
    /// milliweber
    /// </summary>
    C33,

    /// <summary>
    /// mole
    /// </summary>
    C34,

    /// <summary>
    /// mole per cubic decimetre
    /// </summary>
    C35,

    /// <summary>
    /// mole per cubic metre
    /// </summary>
    C36,

    /// <summary>
    /// kilobit
    /// </summary>
    C37,

    /// <summary>
    /// mole per litre
    /// </summary>
    C38,

    /// <summary>
    /// nanoampere
    /// </summary>
    C39,

    /// <summary>
    /// nanocoulomb
    /// </summary>
    C40,

    /// <summary>
    /// nanofarad
    /// </summary>
    C41,

    /// <summary>
    /// nanofarad per metre
    /// </summary>
    C42,

    /// <summary>
    /// nanohenry
    /// </summary>
    C43,

    /// <summary>
    /// nanohenry per metre
    /// </summary>
    C44,

    /// <summary>
    /// nanometre
    /// </summary>
    C45,

    /// <summary>
    /// nanoohm metre
    /// </summary>
    C46,

    /// <summary>
    /// nanosecond
    /// </summary>
    C47,

    /// <summary>
    /// nanotesla
    /// </summary>
    C48,

    /// <summary>
    /// nanowatt
    /// </summary>
    C49,

    /// <summary>
    /// neper
    /// </summary>
    C50,

    /// <summary>
    /// neper per second
    /// </summary>
    C51,

    /// <summary>
    /// picometre
    /// </summary>
    C52,

    /// <summary>
    /// newton metre second
    /// </summary>
    C53,

    /// <summary>
    /// newton metre squared per kilogram squared
    /// </summary>
    C54,

    /// <summary>
    /// newton per square metre
    /// </summary>
    C55,

    /// <summary>
    /// newton per square millimetre
    /// </summary>
    C56,

    /// <summary>
    /// newton second
    /// </summary>
    C57,

    /// <summary>
    /// newton second per metre
    /// </summary>
    C58,

    /// <summary>
    /// octave
    /// </summary>
    C59,

    /// <summary>
    /// ohm centimetre
    /// </summary>
    C60,

    /// <summary>
    /// ohm metre
    /// </summary>
    C61,

    /// <summary>
    /// parsec
    /// </summary>
    C63,

    /// <summary>
    /// pascal per kelvin
    /// </summary>
    C64,

    /// <summary>
    /// pascal second
    /// </summary>
    C65,

    /// <summary>
    /// pascal second per cubic metre
    /// </summary>
    C66,

    /// <summary>
    /// pascal second per metre
    /// </summary>
    C67,

    /// <summary>
    /// petajoule
    /// </summary>
    C68,

    /// <summary>
    /// phon
    /// </summary>
    C69,

    /// <summary>
    /// centipoise
    /// </summary>
    C7,

    /// <summary>
    /// picoampere
    /// </summary>
    C70,

    /// <summary>
    /// picocoulomb
    /// </summary>
    C71,

    /// <summary>
    /// picofarad per metre
    /// </summary>
    C72,

    /// <summary>
    /// picohenry
    /// </summary>
    C73,

    /// <summary>
    /// kilobit per second
    /// </summary>
    C74,

    /// <summary>
    /// picowatt
    /// </summary>
    C75,

    /// <summary>
    /// picowatt per square metre
    /// </summary>
    C76,

    /// <summary>
    /// pound-force
    /// </summary>
    C78,

    /// <summary>
    /// kilovolt ampere hour
    /// </summary>
    C79,

    /// <summary>
    /// millicoulomb per kilogram
    /// </summary>
    C8,

    /// <summary>
    /// rad
    /// </summary>
    C80,

    /// <summary>
    /// radian
    /// </summary>
    C81,

    /// <summary>
    /// radian square metre per mole
    /// </summary>
    C82,

    /// <summary>
    /// radian square metre per kilogram
    /// </summary>
    C83,

    /// <summary>
    /// radian per metre
    /// </summary>
    C84,

    /// <summary>
    /// reciprocal angstrom
    /// </summary>
    C85,

    /// <summary>
    /// reciprocal cubic metre
    /// </summary>
    C86,

    /// <summary>
    /// reciprocal cubic metre per second
    /// </summary>
    C87,

    /// <summary>
    /// reciprocal electron volt per cubic metre
    /// </summary>
    C88,

    /// <summary>
    /// reciprocal henry
    /// </summary>
    C89,

    /// <summary>
    /// coil group
    /// </summary>
    C9,

    /// <summary>
    /// reciprocal joule per cubic metre
    /// </summary>
    C90,

    /// <summary>
    /// reciprocal kelvin or kelvin to the power minus one
    /// </summary>
    C91,

    /// <summary>
    /// reciprocal metre
    /// </summary>
    C92,

    /// <summary>
    /// reciprocal square metre
    /// </summary>
    C93,

    /// <summary>
    /// reciprocal minute
    /// </summary>
    C94,

    /// <summary>
    /// reciprocal mole
    /// </summary>
    C95,

    /// <summary>
    /// reciprocal pascal or pascal to the power minus one
    /// </summary>
    C96,

    /// <summary>
    /// reciprocal second
    /// </summary>
    C97,

    /// <summary>
    /// reciprocal second per metre squared
    /// </summary>
    C99,

    /// <summary>
    /// carrying capacity in metric ton
    /// </summary>
    CCT,

    /// <summary>
    /// candela
    /// </summary>
    CDL,

    /// <summary>
    /// card
    /// </summary>
    CG,

    /// <summary>
    /// coulomb per kilogram
    /// </summary>
    CKG,

    /// <summary>
    /// cental (UK)
    /// </summary>
    CNT,

    /// <summary>
    /// coulomb
    /// </summary>
    COU,

    /// <summary>
    /// content gram
    /// </summary>
    CTG,

    /// <summary>
    /// content ton (metric)
    /// </summary>
    CTN,

    /// <summary>
    /// hundred pound (cwt) / hundred weight (US)
    /// </summary>
    CWA,

    /// <summary>
    /// hundred weight (UK)
    /// </summary>
    CWI,

    /// <summary>
    /// kilowatt hour per hour
    /// </summary>
    D03,

    /// <summary>
    /// lot [unit of weight]
    /// </summary>
    D04,

    /// <summary>
    /// reciprocal second per steradian
    /// </summary>
    D1,

    /// <summary>
    /// siemens per metre
    /// </summary>
    D10,

    /// <summary>
    /// mebibit
    /// </summary>
    D11,

    /// <summary>
    /// siemens square metre per mole
    /// </summary>
    D12,

    /// <summary>
    /// sievert
    /// </summary>
    D13,

    /// <summary>
    /// sone
    /// </summary>
    D15,

    /// <summary>
    /// square centimetre per erg
    /// </summary>
    D16,

    /// <summary>
    /// square centimetre per steradian erg
    /// </summary>
    D17,

    /// <summary>
    /// metre kelvin
    /// </summary>
    D18,

    /// <summary>
    /// square metre kelvin per watt
    /// </summary>
    D19,

    /// <summary>
    /// reciprocal second per steradian metre squared
    /// </summary>
    D2,

    /// <summary>
    /// square metre per joule
    /// </summary>
    D20,

    /// <summary>
    /// square metre per kilogram
    /// </summary>
    D21,

    /// <summary>
    /// square metre per mole
    /// </summary>
    D22,

    /// <summary>
    /// pen gram (protein)
    /// </summary>
    D23,

    /// <summary>
    /// square metre per steradian
    /// </summary>
    D24,

    /// <summary>
    /// square metre per steradian joule
    /// </summary>
    D25,

    /// <summary>
    /// square metre per volt second
    /// </summary>
    D26,

    /// <summary>
    /// steradian
    /// </summary>
    D27,

    /// <summary>
    /// terahertz
    /// </summary>
    D29,

    /// <summary>
    /// terajoule
    /// </summary>
    D30,

    /// <summary>
    /// terawatt
    /// </summary>
    D31,

    /// <summary>
    /// terawatt hour
    /// </summary>
    D32,

    /// <summary>
    /// tesla
    /// </summary>
    D33,

    /// <summary>
    /// tex
    /// </summary>
    D34,

    /// <summary>
    /// megabit
    /// </summary>
    D36,

    /// <summary>
    /// tonne per cubic metre
    /// </summary>
    D41,

    /// <summary>
    /// tropical year
    /// </summary>
    D42,

    /// <summary>
    /// unified atomic mass unit
    /// </summary>
    D43,

    /// <summary>
    /// var
    /// </summary>
    D44,

    /// <summary>
    /// volt squared per kelvin squared
    /// </summary>
    D45,

    /// <summary>
    /// volt per centimetre
    /// </summary>
    D47,

    /// <summary>
    /// volt per kelvin
    /// </summary>
    D48,

    /// <summary>
    /// millivolt per kelvin
    /// </summary>
    D49,

    /// <summary>
    /// kilogram per square centimetre
    /// </summary>
    D5,

    /// <summary>
    /// volt per metre
    /// </summary>
    D50,

    /// <summary>
    /// volt per millimetre
    /// </summary>
    D51,

    /// <summary>
    /// watt per kelvin
    /// </summary>
    D52,

    /// <summary>
    /// watt per metre kelvin
    /// </summary>
    D53,

    /// <summary>
    /// watt per square metre
    /// </summary>
    D54,

    /// <summary>
    /// watt per square metre kelvin
    /// </summary>
    D55,

    /// <summary>
    /// watt per square metre kelvin to the fourth power
    /// </summary>
    D56,

    /// <summary>
    /// watt per steradian
    /// </summary>
    D57,

    /// <summary>
    /// watt per steradian square metre
    /// </summary>
    D58,

    /// <summary>
    /// weber per metre
    /// </summary>
    D59,

    /// <summary>
    /// roentgen per second
    /// </summary>
    D6,

    /// <summary>
    /// weber per millimetre
    /// </summary>
    D60,

    /// <summary>
    /// minute [unit of angle]
    /// </summary>
    D61,

    /// <summary>
    /// second [unit of angle]
    /// </summary>
    D62,

    /// <summary>
    /// book
    /// </summary>
    D63,

    /// <summary>
    /// round
    /// </summary>
    D65,

    /// <summary>
    /// number of words
    /// </summary>
    D68,

    /// <summary>
    /// inch to the fourth power
    /// </summary>
    D69,

    /// <summary>
    /// joule square metre
    /// </summary>
    D73,

    /// <summary>
    /// kilogram per mole
    /// </summary>
    D74,

    /// <summary>
    /// megacoulomb
    /// </summary>
    D77,

    /// <summary>
    /// megajoule per second
    /// </summary>
    D78,

    /// <summary>
    /// microwatt
    /// </summary>
    D80,

    /// <summary>
    /// microtesla
    /// </summary>
    D81,

    /// <summary>
    /// microvolt
    /// </summary>
    D82,

    /// <summary>
    /// millinewton metre
    /// </summary>
    D83,

    /// <summary>
    /// microwatt per square metre
    /// </summary>
    D85,

    /// <summary>
    /// millicoulomb
    /// </summary>
    D86,

    /// <summary>
    /// millimole per kilogram
    /// </summary>
    D87,

    /// <summary>
    /// millicoulomb per cubic metre
    /// </summary>
    D88,

    /// <summary>
    /// millicoulomb per square metre
    /// </summary>
    D89,

    /// <summary>
    /// rem
    /// </summary>
    D91,

    /// <summary>
    /// second per cubic metre
    /// </summary>
    D93,

    /// <summary>
    /// second per cubic metre radian
    /// </summary>
    D94,

    /// <summary>
    /// joule per gram
    /// </summary>
    D95,

    /// <summary>
    /// decare
    /// </summary>
    DAA,

    /// <summary>
    /// ten day
    /// </summary>
    DAD,

    /// <summary>
    /// dry pound
    /// </summary>
    DB,

    /// <summary>
    /// Decibel-milliwatts
    /// </summary>
    DBM,

    /// <summary>
    /// Decibel watt
    /// </summary>
    DBW,

    /// <summary>
    /// degree [unit of angle]
    /// </summary>
    DD,

    /// <summary>
    /// decade
    /// </summary>
    DEC,

    /// <summary>
    /// decigram
    /// </summary>
    DG,

    /// <summary>
    /// decagram
    /// </summary>
    DJ,

    /// <summary>
    /// cubic decametre
    /// </summary>
    DMA,

    /// <summary>
    /// standard kilolitre
    /// </summary>
    DMO,

    /// <summary>
    /// decinewton metre
    /// </summary>
    DN,

    /// <summary>
    /// dozen piece
    /// </summary>
    DPC,

    /// <summary>
    /// dozen pair
    /// </summary>
    DPR,

    /// <summary>
    /// displacement tonnage
    /// </summary>
    DPT,

    /// <summary>
    /// dram (US)
    /// </summary>
    DRA,

    /// <summary>
    /// dram (UK)
    /// </summary>
    DRI,

    /// <summary>
    /// dozen roll
    /// </summary>
    DRL,

    /// <summary>
    /// dry ton
    /// </summary>
    DT,

    /// <summary>
    /// pennyweight
    /// </summary>
    DWT,

    /// <summary>
    /// dozen
    /// </summary>
    DZN,

    /// <summary>
    /// dozen pack
    /// </summary>
    DZP,

    /// <summary>
    /// newton per square centimetre
    /// </summary>
    E01,

    /// <summary>
    /// megawatt hour per hour
    /// </summary>
    E07,

    /// <summary>
    /// megawatt per hertz
    /// </summary>
    E08,

    /// <summary>
    /// milliampere hour
    /// </summary>
    E09,

    /// <summary>
    /// degree day
    /// </summary>
    E10,

    /// <summary>
    /// mille
    /// </summary>
    E12,

    /// <summary>
    /// kilocalorie (international table)
    /// </summary>
    E14,

    /// <summary>
    /// kilocalorie (thermochemical) per hour
    /// </summary>
    E15,

    /// <summary>
    /// million Btu(IT) per hour
    /// </summary>
    E16,

    /// <summary>
    /// cubic foot per second
    /// </summary>
    E17,

    /// <summary>
    /// tonne per hour
    /// </summary>
    E18,

    /// <summary>
    /// ping
    /// </summary>
    E19,

    /// <summary>
    /// megabit per second
    /// </summary>
    E20,

    /// <summary>
    /// shares
    /// </summary>
    E21,

    /// <summary>
    /// TEU
    /// </summary>
    E22,

    /// <summary>
    /// tyre
    /// </summary>
    E23,

    /// <summary>
    /// active unit
    /// </summary>
    E25,

    /// <summary>
    /// dose
    /// </summary>
    E27,

    /// <summary>
    /// air dry ton
    /// </summary>
    E28,

    /// <summary>
    /// strand
    /// </summary>
    E30,

    /// <summary>
    /// square metre per litre
    /// </summary>
    E31,

    /// <summary>
    /// litre per hour
    /// </summary>
    E32,

    /// <summary>
    /// foot per thousand
    /// </summary>
    E33,

    /// <summary>
    /// gigabyte
    /// </summary>
    E34,

    /// <summary>
    /// terabyte
    /// </summary>
    E35,

    /// <summary>
    /// petabyte
    /// </summary>
    E36,

    /// <summary>
    /// pixel
    /// </summary>
    E37,

    /// <summary>
    /// megapixel
    /// </summary>
    E38,

    /// <summary>
    /// dots per inch
    /// </summary>
    E39,

    /// <summary>
    /// gross kilogram
    /// </summary>
    E4,

    /// <summary>
    /// part per hundred thousand
    /// </summary>
    E40,

    /// <summary>
    /// kilogram-force per square millimetre
    /// </summary>
    E41,

    /// <summary>
    /// kilogram-force per square centimetre
    /// </summary>
    E42,

    /// <summary>
    /// joule per square centimetre
    /// </summary>
    E43,

    /// <summary>
    /// kilogram-force metre per square centimetre
    /// </summary>
    E44,

    /// <summary>
    /// milliohm
    /// </summary>
    E45,

    /// <summary>
    /// kilowatt hour per cubic metre
    /// </summary>
    E46,

    /// <summary>
    /// kilowatt hour per kelvin
    /// </summary>
    E47,

    /// <summary>
    /// working day
    /// </summary>
    E49,

    /// <summary>
    /// accounting unit
    /// </summary>
    E50,

    /// <summary>
    /// job
    /// </summary>
    E51,

    /// <summary>
    /// run foot
    /// </summary>
    E52,

    /// <summary>
    /// test
    /// </summary>
    E53,

    /// <summary>
    /// trip
    /// </summary>
    E54,

    /// <summary>
    /// use
    /// </summary>
    E55,

    /// <summary>
    /// well
    /// </summary>
    E56,

    /// <summary>
    /// zone
    /// </summary>
    E57,

    /// <summary>
    /// exabit per second
    /// </summary>
    E58,

    /// <summary>
    /// exbibyte
    /// </summary>
    E59,

    /// <summary>
    /// pebibyte
    /// </summary>
    E60,

    /// <summary>
    /// tebibyte
    /// </summary>
    E61,

    /// <summary>
    /// gibibyte
    /// </summary>
    E62,

    /// <summary>
    /// mebibyte
    /// </summary>
    E63,

    /// <summary>
    /// kibibyte
    /// </summary>
    E64,

    /// <summary>
    /// exbibit per metre
    /// </summary>
    E65,

    /// <summary>
    /// exbibit per square metre
    /// </summary>
    E66,

    /// <summary>
    /// exbibit per cubic metre
    /// </summary>
    E67,

    /// <summary>
    /// gigabyte per second
    /// </summary>
    E68,

    /// <summary>
    /// gibibit per metre
    /// </summary>
    E69,

    /// <summary>
    /// gibibit per square metre
    /// </summary>
    E70,

    /// <summary>
    /// gibibit per cubic metre
    /// </summary>
    E71,

    /// <summary>
    /// kibibit per metre
    /// </summary>
    E72,

    /// <summary>
    /// kibibit per square metre
    /// </summary>
    E73,

    /// <summary>
    /// kibibit per cubic metre
    /// </summary>
    E74,

    /// <summary>
    /// mebibit per metre
    /// </summary>
    E75,

    /// <summary>
    /// mebibit per square metre
    /// </summary>
    E76,

    /// <summary>
    /// mebibit per cubic metre
    /// </summary>
    E77,

    /// <summary>
    /// petabit
    /// </summary>
    E78,

    /// <summary>
    /// petabit per second
    /// </summary>
    E79,

    /// <summary>
    /// pebibit per metre
    /// </summary>
    E80,

    /// <summary>
    /// pebibit per square metre
    /// </summary>
    E81,

    /// <summary>
    /// pebibit per cubic metre
    /// </summary>
    E82,

    /// <summary>
    /// terabit
    /// </summary>
    E83,

    /// <summary>
    /// terabit per second
    /// </summary>
    E84,

    /// <summary>
    /// tebibit per metre
    /// </summary>
    E85,

    /// <summary>
    /// tebibit per cubic metre
    /// </summary>
    E86,

    /// <summary>
    /// tebibit per square metre
    /// </summary>
    E87,

    /// <summary>
    /// bit per metre
    /// </summary>
    E88,

    /// <summary>
    /// bit per square metre
    /// </summary>
    E89,

    /// <summary>
    /// reciprocal centimetre
    /// </summary>
    E90,

    /// <summary>
    /// reciprocal day
    /// </summary>
    E91,

    /// <summary>
    /// cubic decimetre per hour
    /// </summary>
    E92,

    /// <summary>
    /// kilogram per hour
    /// </summary>
    E93,

    /// <summary>
    /// kilomole per second
    /// </summary>
    E94,

    /// <summary>
    /// mole per second
    /// </summary>
    E95,

    /// <summary>
    /// degree per second
    /// </summary>
    E96,

    /// <summary>
    /// millimetre per degree Celcius metre
    /// </summary>
    E97,

    /// <summary>
    /// degree Celsius per kelvin
    /// </summary>
    E98,

    /// <summary>
    /// hectopascal per bar
    /// </summary>
    E99,

    /// <summary>
    /// electronic mail box
    /// </summary>
    EB,

    /// <summary>
    /// equivalent gallon
    /// </summary>
    EQ,

    /// <summary>
    /// bit per cubic metre
    /// </summary>
    F01,

    /// <summary>
    /// kelvin per kelvin
    /// </summary>
    F02,

    /// <summary>
    /// kilopascal per bar
    /// </summary>
    F03,

    /// <summary>
    /// millibar per bar
    /// </summary>
    F04,

    /// <summary>
    /// megapascal per bar
    /// </summary>
    F05,

    /// <summary>
    /// poise per bar
    /// </summary>
    F06,

    /// <summary>
    /// pascal per bar
    /// </summary>
    F07,

    /// <summary>
    /// milliampere per inch
    /// </summary>
    F08,

    /// <summary>
    /// kelvin per hour
    /// </summary>
    F10,

    /// <summary>
    /// kelvin per minute
    /// </summary>
    F11,

    /// <summary>
    /// kelvin per second
    /// </summary>
    F12,

    /// <summary>
    /// slug
    /// </summary>
    F13,

    /// <summary>
    /// gram per kelvin
    /// </summary>
    F14,

    /// <summary>
    /// kilogram per kelvin
    /// </summary>
    F15,

    /// <summary>
    /// milligram per kelvin
    /// </summary>
    F16,

    /// <summary>
    /// pound-force per foot
    /// </summary>
    F17,

    /// <summary>
    /// kilogram square centimetre
    /// </summary>
    F18,

    /// <summary>
    /// kilogram square millimetre
    /// </summary>
    F19,

    /// <summary>
    /// pound inch squared
    /// </summary>
    F20,

    /// <summary>
    /// pound-force inch
    /// </summary>
    F21,

    /// <summary>
    /// pound-force foot per ampere
    /// </summary>
    F22,

    /// <summary>
    /// gram per cubic decimetre
    /// </summary>
    F23,

    /// <summary>
    /// kilogram per kilomol
    /// </summary>
    F24,

    /// <summary>
    /// gram per hertz
    /// </summary>
    F25,

    /// <summary>
    /// gram per day
    /// </summary>
    F26,

    /// <summary>
    /// gram per hour
    /// </summary>
    F27,

    /// <summary>
    /// gram per minute
    /// </summary>
    F28,

    /// <summary>
    /// gram per second
    /// </summary>
    F29,

    /// <summary>
    /// kilogram per day
    /// </summary>
    F30,

    /// <summary>
    /// kilogram per minute
    /// </summary>
    F31,

    /// <summary>
    /// milligram per day
    /// </summary>
    F32,

    /// <summary>
    /// milligram per minute
    /// </summary>
    F33,

    /// <summary>
    /// milligram per second
    /// </summary>
    F34,

    /// <summary>
    /// gram per day kelvin
    /// </summary>
    F35,

    /// <summary>
    /// gram per hour kelvin
    /// </summary>
    F36,

    /// <summary>
    /// gram per minute kelvin
    /// </summary>
    F37,

    /// <summary>
    /// gram per second kelvin
    /// </summary>
    F38,

    /// <summary>
    /// kilogram per day kelvin
    /// </summary>
    F39,

    /// <summary>
    /// kilogram per hour kelvin
    /// </summary>
    F40,

    /// <summary>
    /// kilogram per minute kelvin
    /// </summary>
    F41,

    /// <summary>
    /// kilogram per second kelvin
    /// </summary>
    F42,

    /// <summary>
    /// milligram per day kelvin
    /// </summary>
    F43,

    /// <summary>
    /// milligram per hour kelvin
    /// </summary>
    F44,

    /// <summary>
    /// milligram per minute kelvin
    /// </summary>
    F45,

    /// <summary>
    /// milligram per second kelvin
    /// </summary>
    F46,

    /// <summary>
    /// newton per millimetre
    /// </summary>
    F47,

    /// <summary>
    /// pound-force per inch
    /// </summary>
    F48,

    /// <summary>
    /// rod [unit of distance]
    /// </summary>
    F49,

    /// <summary>
    /// micrometre per kelvin
    /// </summary>
    F50,

    /// <summary>
    /// centimetre per kelvin
    /// </summary>
    F51,

    /// <summary>
    /// metre per kelvin
    /// </summary>
    F52,

    /// <summary>
    /// millimetre per kelvin
    /// </summary>
    F53,

    /// <summary>
    /// milliohm per metre
    /// </summary>
    F54,

    /// <summary>
    /// ohm per mile (statute mile)
    /// </summary>
    F55,

    /// <summary>
    /// ohm per kilometre
    /// </summary>
    F56,

    /// <summary>
    /// milliampere per pound-force per square inch
    /// </summary>
    F57,

    /// <summary>
    /// reciprocal bar
    /// </summary>
    F58,

    /// <summary>
    /// milliampere per bar
    /// </summary>
    F59,

    /// <summary>
    /// degree Celsius per bar
    /// </summary>
    F60,

    /// <summary>
    /// kelvin per bar
    /// </summary>
    F61,

    /// <summary>
    /// gram per day bar
    /// </summary>
    F62,

    /// <summary>
    /// gram per hour bar
    /// </summary>
    F63,

    /// <summary>
    /// gram per minute bar
    /// </summary>
    F64,

    /// <summary>
    /// gram per second bar
    /// </summary>
    F65,

    /// <summary>
    /// kilogram per day bar
    /// </summary>
    F66,

    /// <summary>
    /// kilogram per hour bar
    /// </summary>
    F67,

    /// <summary>
    /// kilogram per minute bar
    /// </summary>
    F68,

    /// <summary>
    /// kilogram per second bar
    /// </summary>
    F69,

    /// <summary>
    /// milligram per day bar
    /// </summary>
    F70,

    /// <summary>
    /// milligram per hour bar
    /// </summary>
    F71,

    /// <summary>
    /// milligram per minute bar
    /// </summary>
    F72,

    /// <summary>
    /// milligram per second bar
    /// </summary>
    F73,

    /// <summary>
    /// gram per bar
    /// </summary>
    F74,

    /// <summary>
    /// milligram per bar
    /// </summary>
    F75,

    /// <summary>
    /// milliampere per millimetre
    /// </summary>
    F76,

    /// <summary>
    /// pascal second per kelvin
    /// </summary>
    F77,

    /// <summary>
    /// inch of water
    /// </summary>
    F78,

    /// <summary>
    /// inch of mercury
    /// </summary>
    F79,

    /// <summary>
    /// water horse power
    /// </summary>
    F80,

    /// <summary>
    /// bar per kelvin
    /// </summary>
    F81,

    /// <summary>
    /// hectopascal per kelvin
    /// </summary>
    F82,

    /// <summary>
    /// kilopascal per kelvin
    /// </summary>
    F83,

    /// <summary>
    /// millibar per kelvin
    /// </summary>
    F84,

    /// <summary>
    /// megapascal per kelvin
    /// </summary>
    F85,

    /// <summary>
    /// poise per kelvin
    /// </summary>
    F86,

    /// <summary>
    /// volt per litre minute
    /// </summary>
    F87,

    /// <summary>
    /// newton centimetre
    /// </summary>
    F88,

    /// <summary>
    /// newton metre per degree
    /// </summary>
    F89,

    /// <summary>
    /// newton metre per ampere
    /// </summary>
    F90,

    /// <summary>
    /// bar litre per second
    /// </summary>
    F91,

    /// <summary>
    /// bar cubic metre per second
    /// </summary>
    F92,

    /// <summary>
    /// hectopascal litre per second
    /// </summary>
    F93,

    /// <summary>
    /// hectopascal cubic metre per second
    /// </summary>
    F94,

    /// <summary>
    /// millibar litre per second
    /// </summary>
    F95,

    /// <summary>
    /// millibar cubic metre per second
    /// </summary>
    F96,

    /// <summary>
    /// megapascal litre per second
    /// </summary>
    F97,

    /// <summary>
    /// megapascal cubic metre per second
    /// </summary>
    F98,

    /// <summary>
    /// pascal litre per second
    /// </summary>
    F99,

    /// <summary>
    /// degree Fahrenheit
    /// </summary>
    FAH,

    /// <summary>
    /// farad
    /// </summary>
    FAR,

    /// <summary>
    /// fibre metre
    /// </summary>
    FBM,

    /// <summary>
    /// thousand cubic foot
    /// </summary>
    FC,

    /// <summary>
    /// failures in time
    /// </summary>
    FIT,

    /// <summary>
    /// flake ton
    /// </summary>
    FL,

    /// <summary>
    /// Formazin nephelometric unit
    /// </summary>
    FNU,

    /// <summary>
    /// pound per square foot
    /// </summary>
    FP,

    /// <summary>
    /// foot per minute
    /// </summary>
    FR,

    /// <summary>
    /// foot per second
    /// </summary>
    FS,

    /// <summary>
    /// square foot
    /// </summary>
    FTK,

    /// <summary>
    /// cubic foot
    /// </summary>
    FTQ,

    /// <summary>
    /// pascal cubic metre per second
    /// </summary>
    G01,

    /// <summary>
    /// centimetre per bar
    /// </summary>
    G04,

    /// <summary>
    /// metre per bar
    /// </summary>
    G05,

    /// <summary>
    /// millimetre per bar
    /// </summary>
    G06,

    /// <summary>
    /// square inch per second
    /// </summary>
    G08,

    /// <summary>
    /// square metre per second kelvin
    /// </summary>
    G09,

    /// <summary>
    /// stokes per kelvin
    /// </summary>
    G10,

    /// <summary>
    /// gram per cubic centimetre bar
    /// </summary>
    G11,

    /// <summary>
    /// gram per cubic decimetre bar
    /// </summary>
    G12,

    /// <summary>
    /// gram per litre bar
    /// </summary>
    G13,

    /// <summary>
    /// gram per cubic metre bar
    /// </summary>
    G14,

    /// <summary>
    /// gram per millilitre bar
    /// </summary>
    G15,

    /// <summary>
    /// kilogram per cubic centimetre bar
    /// </summary>
    G16,

    /// <summary>
    /// kilogram per litre bar
    /// </summary>
    G17,

    /// <summary>
    /// kilogram per cubic metre bar
    /// </summary>
    G18,

    /// <summary>
    /// newton metre per kilogram
    /// </summary>
    G19,

    /// <summary>
    /// US gallon per minute
    /// </summary>
    G2,

    /// <summary>
    /// pound-force foot per pound
    /// </summary>
    G20,

    /// <summary>
    /// cup [unit of volume]
    /// </summary>
    G21,

    /// <summary>
    /// peck
    /// </summary>
    G23,

    /// <summary>
    /// tablespoon (US)
    /// </summary>
    G24,

    /// <summary>
    /// teaspoon (US)
    /// </summary>
    G25,

    /// <summary>
    /// cubic centimetre per kelvin
    /// </summary>
    G27,

    /// <summary>
    /// litre per kelvin
    /// </summary>
    G28,

    /// <summary>
    /// cubic metre per kelvin
    /// </summary>
    G29,

    /// <summary>
    /// Imperial gallon per minute
    /// </summary>
    G3,

    /// <summary>
    /// millilitre per kelvin
    /// </summary>
    G30,

    /// <summary>
    /// kilogram per cubic centimetre
    /// </summary>
    G31,

    /// <summary>
    /// ounce (avoirdupois) per cubic yard
    /// </summary>
    G32,

    /// <summary>
    /// gram per cubic centimetre kelvin
    /// </summary>
    G33,

    /// <summary>
    /// gram per cubic decimetre kelvin
    /// </summary>
    G34,

    /// <summary>
    /// gram per litre kelvin
    /// </summary>
    G35,

    /// <summary>
    /// gram per cubic metre kelvin
    /// </summary>
    G36,

    /// <summary>
    /// gram per millilitre kelvin
    /// </summary>
    G37,

    /// <summary>
    /// kilogram per cubic centimetre kelvin
    /// </summary>
    G38,

    /// <summary>
    /// kilogram per litre kelvin
    /// </summary>
    G39,

    /// <summary>
    /// kilogram per cubic metre kelvin
    /// </summary>
    G40,

    /// <summary>
    /// square metre per second bar
    /// </summary>
    G41,

    /// <summary>
    /// microsiemens per centimetre
    /// </summary>
    G42,

    /// <summary>
    /// microsiemens per metre
    /// </summary>
    G43,

    /// <summary>
    /// nanosiemens per centimetre
    /// </summary>
    G44,

    /// <summary>
    /// nanosiemens per metre
    /// </summary>
    G45,

    /// <summary>
    /// stokes per bar
    /// </summary>
    G46,

    /// <summary>
    /// cubic centimetre per day
    /// </summary>
    G47,

    /// <summary>
    /// cubic centimetre per hour
    /// </summary>
    G48,

    /// <summary>
    /// cubic centimetre per minute
    /// </summary>
    G49,

    /// <summary>
    /// gallon (US) per hour
    /// </summary>
    G50,

    /// <summary>
    /// litre per second
    /// </summary>
    G51,

    /// <summary>
    /// cubic metre per day
    /// </summary>
    G52,

    /// <summary>
    /// cubic metre per minute
    /// </summary>
    G53,

    /// <summary>
    /// millilitre per day
    /// </summary>
    G54,

    /// <summary>
    /// millilitre per hour
    /// </summary>
    G55,

    /// <summary>
    /// cubic inch per hour
    /// </summary>
    G56,

    /// <summary>
    /// cubic inch per minute
    /// </summary>
    G57,

    /// <summary>
    /// cubic inch per second
    /// </summary>
    G58,

    /// <summary>
    /// milliampere per litre minute
    /// </summary>
    G59,

    /// <summary>
    /// volt per bar
    /// </summary>
    G60,

    /// <summary>
    /// cubic centimetre per day kelvin
    /// </summary>
    G61,

    /// <summary>
    /// cubic centimetre per hour kelvin
    /// </summary>
    G62,

    /// <summary>
    /// cubic centimetre per minute kelvin
    /// </summary>
    G63,

    /// <summary>
    /// cubic centimetre per second kelvin
    /// </summary>
    G64,

    /// <summary>
    /// litre per day kelvin
    /// </summary>
    G65,

    /// <summary>
    /// litre per hour kelvin
    /// </summary>
    G66,

    /// <summary>
    /// litre per minute kelvin
    /// </summary>
    G67,

    /// <summary>
    /// litre per second kelvin
    /// </summary>
    G68,

    /// <summary>
    /// cubic metre per day kelvin
    /// </summary>
    G69,

    /// <summary>
    /// cubic metre per hour kelvin
    /// </summary>
    G70,

    /// <summary>
    /// cubic metre per minute kelvin
    /// </summary>
    G71,

    /// <summary>
    /// cubic metre per second kelvin
    /// </summary>
    G72,

    /// <summary>
    /// millilitre per day kelvin
    /// </summary>
    G73,

    /// <summary>
    /// millilitre per hour kelvin
    /// </summary>
    G74,

    /// <summary>
    /// millilitre per minute kelvin
    /// </summary>
    G75,

    /// <summary>
    /// millilitre per second kelvin
    /// </summary>
    G76,

    /// <summary>
    /// millimetre to the fourth power
    /// </summary>
    G77,

    /// <summary>
    /// cubic centimetre per day bar
    /// </summary>
    G78,

    /// <summary>
    /// cubic centimetre per hour bar
    /// </summary>
    G79,

    /// <summary>
    /// cubic centimetre per minute bar
    /// </summary>
    G80,

    /// <summary>
    /// cubic centimetre per second bar
    /// </summary>
    G81,

    /// <summary>
    /// litre per day bar
    /// </summary>
    G82,

    /// <summary>
    /// litre per hour bar
    /// </summary>
    G83,

    /// <summary>
    /// litre per minute bar
    /// </summary>
    G84,

    /// <summary>
    /// litre per second bar
    /// </summary>
    G85,

    /// <summary>
    /// cubic metre per day bar
    /// </summary>
    G86,

    /// <summary>
    /// cubic metre per hour bar
    /// </summary>
    G87,

    /// <summary>
    /// cubic metre per minute bar
    /// </summary>
    G88,

    /// <summary>
    /// cubic metre per second bar
    /// </summary>
    G89,

    /// <summary>
    /// millilitre per day bar
    /// </summary>
    G90,

    /// <summary>
    /// millilitre per hour bar
    /// </summary>
    G91,

    /// <summary>
    /// millilitre per minute bar
    /// </summary>
    G92,

    /// <summary>
    /// millilitre per second bar
    /// </summary>
    G93,

    /// <summary>
    /// cubic centimetre per bar
    /// </summary>
    G94,

    /// <summary>
    /// litre per bar
    /// </summary>
    G95,

    /// <summary>
    /// cubic metre per bar
    /// </summary>
    G96,

    /// <summary>
    /// millilitre per bar
    /// </summary>
    G97,

    /// <summary>
    /// microhenry per kiloohm
    /// </summary>
    G98,

    /// <summary>
    /// microhenry per ohm
    /// </summary>
    G99,

    /// <summary>
    /// gallon (US) per day
    /// </summary>
    GB,

    /// <summary>
    /// gigabecquerel
    /// </summary>
    GBQ,

    /// <summary>
    /// gram, dry weight
    /// </summary>
    GDW,

    /// <summary>
    /// pound per gallon (US)
    /// </summary>
    GE,

    /// <summary>
    /// gram per metre (gram per 100 centimetres)
    /// </summary>
    GF,

    /// <summary>
    /// gram of fissile isotope
    /// </summary>
    GFI,

    /// <summary>
    /// great gross
    /// </summary>
    GGR,

    /// <summary>
    /// gill (US)
    /// </summary>
    GIA,

    /// <summary>
    /// gram, including container
    /// </summary>
    GIC,

    /// <summary>
    /// gill (UK)
    /// </summary>
    GII,

    /// <summary>
    /// gram, including inner packaging
    /// </summary>
    GIP,

    /// <summary>
    /// gram per millilitre
    /// </summary>
    GJ,

    /// <summary>
    /// gram per litre
    /// </summary>
    GL,

    /// <summary>
    /// dry gallon (US)
    /// </summary>
    GLD,

    /// <summary>
    /// gallon (UK)
    /// </summary>
    GLI,

    /// <summary>
    /// gallon (US)
    /// </summary>
    GLL,

    /// <summary>
    /// gram per square metre
    /// </summary>
    GM,

    /// <summary>
    /// milligram per square metre
    /// </summary>
    GO,

    /// <summary>
    /// milligram per cubic metre
    /// </summary>
    GP,

    /// <summary>
    /// microgram per cubic metre
    /// </summary>
    GQ,

    /// <summary>
    /// grain
    /// </summary>
    GRN,

    /// <summary>
    /// gross
    /// </summary>
    GRO,

    /// <summary>
    /// henry per kiloohm
    /// </summary>
    H03,

    /// <summary>
    /// henry per ohm
    /// </summary>
    H04,

    /// <summary>
    /// millihenry per kiloohm
    /// </summary>
    H05,

    /// <summary>
    /// millihenry per ohm
    /// </summary>
    H06,

    /// <summary>
    /// pascal second per bar
    /// </summary>
    H07,

    /// <summary>
    /// microbecquerel
    /// </summary>
    H08,

    /// <summary>
    /// reciprocal year
    /// </summary>
    H09,

    /// <summary>
    /// reciprocal hour
    /// </summary>
    H10,

    /// <summary>
    /// reciprocal month
    /// </summary>
    H11,

    /// <summary>
    /// degree Celsius per hour
    /// </summary>
    H12,

    /// <summary>
    /// degree Celsius per minute
    /// </summary>
    H13,

    /// <summary>
    /// degree Celsius per second
    /// </summary>
    H14,

    /// <summary>
    /// square centimetre per gram
    /// </summary>
    H15,

    /// <summary>
    /// square decametre
    /// </summary>
    H16,

    /// <summary>
    /// cubic hectometre
    /// </summary>
    H19,

    /// <summary>
    /// cubic kilometre
    /// </summary>
    H20,

    /// <summary>
    /// blank
    /// </summary>
    H21,

    /// <summary>
    /// volt square inch per pound-force
    /// </summary>
    H22,

    /// <summary>
    /// volt per inch
    /// </summary>
    H23,

    /// <summary>
    /// volt per microsecond
    /// </summary>
    H24,

    /// <summary>
    /// percent per kelvin
    /// </summary>
    H25,

    /// <summary>
    /// ohm per metre
    /// </summary>
    H26,

    /// <summary>
    /// degree per metre
    /// </summary>
    H27,

    /// <summary>
    /// microfarad per kilometre
    /// </summary>
    H28,

    /// <summary>
    /// microgram per litre
    /// </summary>
    H29,

    /// <summary>
    /// square micrometre (square micron)
    /// </summary>
    H30,

    /// <summary>
    /// ampere per kilogram
    /// </summary>
    H31,

    /// <summary>
    /// ampere squared second
    /// </summary>
    H32,

    /// <summary>
    /// farad per kilometre
    /// </summary>
    H33,

    /// <summary>
    /// hertz metre
    /// </summary>
    H34,

    /// <summary>
    /// kelvin metre per watt
    /// </summary>
    H35,

    /// <summary>
    /// megaohm per kilometre
    /// </summary>
    H36,

    /// <summary>
    /// megaohm per metre
    /// </summary>
    H37,

    /// <summary>
    /// megaampere
    /// </summary>
    H38,

    /// <summary>
    /// megahertz kilometre
    /// </summary>
    H39,

    /// <summary>
    /// newton per ampere
    /// </summary>
    H40,

    /// <summary>
    /// newton metre watt to the power minus 0,5
    /// </summary>
    H41,

    /// <summary>
    /// pascal per metre
    /// </summary>
    H42,

    /// <summary>
    /// siemens per centimetre
    /// </summary>
    H43,

    /// <summary>
    /// teraohm
    /// </summary>
    H44,

    /// <summary>
    /// volt second per metre
    /// </summary>
    H45,

    /// <summary>
    /// volt per second
    /// </summary>
    H46,

    /// <summary>
    /// watt per cubic metre
    /// </summary>
    H47,

    /// <summary>
    /// attofarad
    /// </summary>
    H48,

    /// <summary>
    /// centimetre per hour
    /// </summary>
    H49,

    /// <summary>
    /// reciprocal cubic centimetre
    /// </summary>
    H50,

    /// <summary>
    /// decibel per kilometre
    /// </summary>
    H51,

    /// <summary>
    /// decibel per metre
    /// </summary>
    H52,

    /// <summary>
    /// kilogram per bar
    /// </summary>
    H53,

    /// <summary>
    /// kilogram per cubic decimetre kelvin
    /// </summary>
    H54,

    /// <summary>
    /// kilogram per cubic decimetre bar
    /// </summary>
    H55,

    /// <summary>
    /// kilogram per square metre second
    /// </summary>
    H56,

    /// <summary>
    /// inch per two pi radiant
    /// </summary>
    H57,

    /// <summary>
    /// metre per volt second
    /// </summary>
    H58,

    /// <summary>
    /// square metre per newton
    /// </summary>
    H59,

    /// <summary>
    /// cubic metre per cubic metre
    /// </summary>
    H60,

    /// <summary>
    /// millisiemens per centimetre
    /// </summary>
    H61,

    /// <summary>
    /// millivolt per minute
    /// </summary>
    H62,

    /// <summary>
    /// milligram per square centimetre
    /// </summary>
    H63,

    /// <summary>
    /// milligram per gram
    /// </summary>
    H64,

    /// <summary>
    /// millilitre per cubic metre
    /// </summary>
    H65,

    /// <summary>
    /// millimetre per year
    /// </summary>
    H66,

    /// <summary>
    /// millimetre per hour
    /// </summary>
    H67,

    /// <summary>
    /// millimole per gram
    /// </summary>
    H68,

    /// <summary>
    /// picopascal per kilometre
    /// </summary>
    H69,

    /// <summary>
    /// picosecond
    /// </summary>
    H70,

    /// <summary>
    /// percent per month
    /// </summary>
    H71,

    /// <summary>
    /// percent per hectobar
    /// </summary>
    H72,

    /// <summary>
    /// percent per decakelvin
    /// </summary>
    H73,

    /// <summary>
    /// watt per metre
    /// </summary>
    H74,

    /// <summary>
    /// decapascal
    /// </summary>
    H75,

    /// <summary>
    /// gram per millimetre
    /// </summary>
    H76,

    /// <summary>
    /// module width
    /// </summary>
    H77,

    /// <summary>
    /// French gauge
    /// </summary>
    H79,

    /// <summary>
    /// rack unit
    /// </summary>
    H80,

    /// <summary>
    /// millimetre per minute
    /// </summary>
    H81,

    /// <summary>
    /// big point
    /// </summary>
    H82,

    /// <summary>
    /// litre per kilogram
    /// </summary>
    H83,

    /// <summary>
    /// gram millimetre
    /// </summary>
    H84,

    /// <summary>
    /// reciprocal week
    /// </summary>
    H85,

    /// <summary>
    /// megaohm kilometre
    /// </summary>
    H88,

    /// <summary>
    /// percent per ohm
    /// </summary>
    H89,

    /// <summary>
    /// percent per degree
    /// </summary>
    H90,

    /// <summary>
    /// percent per ten thousand
    /// </summary>
    H91,

    /// <summary>
    /// percent per one hundred thousand
    /// </summary>
    H92,

    /// <summary>
    /// percent per hundred
    /// </summary>
    H93,

    /// <summary>
    /// percent per thousand
    /// </summary>
    H94,

    /// <summary>
    /// percent per volt
    /// </summary>
    H95,

    /// <summary>
    /// percent per bar
    /// </summary>
    H96,

    /// <summary>
    /// percent per inch
    /// </summary>
    H98,

    /// <summary>
    /// percent per metre
    /// </summary>
    H99,

    /// <summary>
    /// hank
    /// </summary>
    HA,

    /// <summary>
    /// Piece Day
    /// </summary>
    HAD,

    /// <summary>
    /// hectobar
    /// </summary>
    HBA,

    /// <summary>
    /// hundred boxes
    /// </summary>
    HBX,

    /// <summary>
    /// hundred count
    /// </summary>
    HC,

    /// <summary>
    /// hundred kilogram, dry weight
    /// </summary>
    HDW,

    /// <summary>
    /// head
    /// </summary>
    HEA,

    /// <summary>
    /// hectogram
    /// </summary>
    HGM,

    /// <summary>
    /// hundred cubic foot
    /// </summary>
    HH,

    /// <summary>
    /// hundred international unit
    /// </summary>
    HIU,

    /// <summary>
    /// hundred kilogram, net mass
    /// </summary>
    HKM,

    /// <summary>
    /// mile per hour (statute mile)
    /// </summary>
    HM,

    /// <summary>
    /// Piece Month
    /// </summary>
    HMO,

    /// <summary>
    /// million cubic metre
    /// </summary>
    HMQ,

    /// <summary>
    /// hectometre
    /// </summary>
    HMT,

    /// <summary>
    /// hectolitre of pure alcohol
    /// </summary>
    HPA,

    /// <summary>
    /// hertz
    /// </summary>
    HTZ,

    /// <summary>
    /// Piece Week
    /// </summary>
    HWE,

    /// <summary>
    /// inch pound (pound inch)
    /// </summary>
    IA,

    /// <summary>
    /// international sugar degree
    /// </summary>
    ISD,

    /// <summary>
    /// inch per second
    /// </summary>
    IU,

    /// <summary>
    /// international unit per gram
    /// </summary>
    IUG,

    /// <summary>
    /// inch per second squared
    /// </summary>
    IV,

    /// <summary>
    /// percent per millimetre
    /// </summary>
    J10,

    /// <summary>
    /// per mille per psi
    /// </summary>
    J12,

    /// <summary>
    /// degree API
    /// </summary>
    J13,

    /// <summary>
    /// degree Baume (origin scale)
    /// </summary>
    J14,

    /// <summary>
    /// degree Baume (US heavy)
    /// </summary>
    J15,

    /// <summary>
    /// degree Baume (US light)
    /// </summary>
    J16,

    /// <summary>
    /// degree Balling
    /// </summary>
    J17,

    /// <summary>
    /// degree Brix
    /// </summary>
    J18,

    /// <summary>
    /// degree Fahrenheit hour square foot per British thermal unit (thermochemical)
    /// </summary>
    J19,

    /// <summary>
    /// joule per kilogram
    /// </summary>
    J2,

    /// <summary>
    /// degree Fahrenheit per kelvin
    /// </summary>
    J20,

    /// <summary>
    /// degree Fahrenheit per bar
    /// </summary>
    J21,

    /// <summary>
    /// degree Fahrenheit hour square foot per British thermal unit (international table)
    /// </summary>
    J22,

    /// <summary>
    /// degree Fahrenheit per hour
    /// </summary>
    J23,

    /// <summary>
    /// degree Fahrenheit per minute
    /// </summary>
    J24,

    /// <summary>
    /// degree Fahrenheit per second
    /// </summary>
    J25,

    /// <summary>
    /// reciprocal degree Fahrenheit
    /// </summary>
    J26,

    /// <summary>
    /// degree Oechsle
    /// </summary>
    J27,

    /// <summary>
    /// degree Rankine per hour
    /// </summary>
    J28,

    /// <summary>
    /// degree Rankine per minute
    /// </summary>
    J29,

    /// <summary>
    /// degree Rankine per second
    /// </summary>
    J30,

    /// <summary>
    /// degree Twaddell
    /// </summary>
    J31,

    /// <summary>
    /// micropoise
    /// </summary>
    J32,

    /// <summary>
    /// microgram per kilogram
    /// </summary>
    J33,

    /// <summary>
    /// microgram per cubic metre kelvin
    /// </summary>
    J34,

    /// <summary>
    /// microgram per cubic metre bar
    /// </summary>
    J35,

    /// <summary>
    /// microlitre per litre
    /// </summary>
    J36,

    /// <summary>
    /// baud
    /// </summary>
    J38,

    /// <summary>
    /// British thermal unit (mean)
    /// </summary>
    J39,

    /// <summary>
    /// British thermal unit (international table) foot per hour square foot degree Fahrenheit
    /// </summary>
    J40,

    /// <summary>
    /// British thermal unit (international table) inch per hour square foot degree Fahrenheit
    /// </summary>
    J41,

    /// <summary>
    /// British thermal unit (international table) inch per second square foot degree Fahrenheit
    /// </summary>
    J42,

    /// <summary>
    /// British thermal unit (international table) per pound degree Fahrenheit
    /// </summary>
    J43,

    /// <summary>
    /// British thermal unit (international table) per minute
    /// </summary>
    J44,

    /// <summary>
    /// British thermal unit (international table) per second
    /// </summary>
    J45,

    /// <summary>
    /// British thermal unit (thermochemical) foot per hour square foot degree Fahrenheit
    /// </summary>
    J46,

    /// <summary>
    /// British thermal unit (thermochemical) per hour
    /// </summary>
    J47,

    /// <summary>
    /// British thermal unit (thermochemical) inch per hour square foot degree Fahrenheit
    /// </summary>
    J48,

    /// <summary>
    /// British thermal unit (thermochemical) inch per second square foot degree Fahrenheit
    /// </summary>
    J49,

    /// <summary>
    /// British thermal unit (thermochemical) per pound degree Fahrenheit
    /// </summary>
    J50,

    /// <summary>
    /// British thermal unit (thermochemical) per minute
    /// </summary>
    J51,

    /// <summary>
    /// British thermal unit (thermochemical) per second
    /// </summary>
    J52,

    /// <summary>
    /// coulomb square metre per kilogram
    /// </summary>
    J53,

    /// <summary>
    /// megabaud
    /// </summary>
    J54,

    /// <summary>
    /// watt second
    /// </summary>
    J55,

    /// <summary>
    /// bar per bar
    /// </summary>
    J56,

    /// <summary>
    /// barrel (UK petroleum)
    /// </summary>
    J57,

    /// <summary>
    /// barrel (UK petroleum) per minute
    /// </summary>
    J58,

    /// <summary>
    /// barrel (UK petroleum) per day
    /// </summary>
    J59,

    /// <summary>
    /// barrel (UK petroleum) per hour
    /// </summary>
    J60,

    /// <summary>
    /// barrel (UK petroleum) per second
    /// </summary>
    J61,

    /// <summary>
    /// barrel (US petroleum) per hour
    /// </summary>
    J62,

    /// <summary>
    /// barrel (US petroleum) per second
    /// </summary>
    J63,

    /// <summary>
    /// bushel (UK) per day
    /// </summary>
    J64,

    /// <summary>
    /// bushel (UK) per hour
    /// </summary>
    J65,

    /// <summary>
    /// bushel (UK) per minute
    /// </summary>
    J66,

    /// <summary>
    /// bushel (UK) per second
    /// </summary>
    J67,

    /// <summary>
    /// bushel (US dry) per day
    /// </summary>
    J68,

    /// <summary>
    /// bushel (US dry) per hour
    /// </summary>
    J69,

    /// <summary>
    /// bushel (US dry) per minute
    /// </summary>
    J70,

    /// <summary>
    /// bushel (US dry) per second
    /// </summary>
    J71,

    /// <summary>
    /// centinewton metre
    /// </summary>
    J72,

    /// <summary>
    /// centipoise per kelvin
    /// </summary>
    J73,

    /// <summary>
    /// centipoise per bar
    /// </summary>
    J74,

    /// <summary>
    /// calorie (mean)
    /// </summary>
    J75,

    /// <summary>
    /// calorie (international table) per gram degree Celsius
    /// </summary>
    J76,

    /// <summary>
    /// calorie (thermochemical) per centimetre second degree Celsius
    /// </summary>
    J78,

    /// <summary>
    /// calorie (thermochemical) per gram degree Celsius
    /// </summary>
    J79,

    /// <summary>
    /// calorie (thermochemical) per minute
    /// </summary>
    J81,

    /// <summary>
    /// calorie (thermochemical) per second
    /// </summary>
    J82,

    /// <summary>
    /// clo
    /// </summary>
    J83,

    /// <summary>
    /// centimetre per second kelvin
    /// </summary>
    J84,

    /// <summary>
    /// centimetre per second bar
    /// </summary>
    J85,

    /// <summary>
    /// cubic centimetre per cubic metre
    /// </summary>
    J87,

    /// <summary>
    /// cubic decimetre per day
    /// </summary>
    J90,

    /// <summary>
    /// cubic decimetre per cubic metre
    /// </summary>
    J91,

    /// <summary>
    /// cubic decimetre per minute
    /// </summary>
    J92,

    /// <summary>
    /// cubic decimetre per second
    /// </summary>
    J93,

    /// <summary>
    /// ounce (UK fluid) per day
    /// </summary>
    J95,

    /// <summary>
    /// ounce (UK fluid) per hour
    /// </summary>
    J96,

    /// <summary>
    /// ounce (UK fluid) per minute
    /// </summary>
    J97,

    /// <summary>
    /// ounce (UK fluid) per second
    /// </summary>
    J98,

    /// <summary>
    /// ounce (US fluid) per day
    /// </summary>
    J99,

    /// <summary>
    /// joule per kelvin
    /// </summary>
    JE,

    /// <summary>
    /// megajoule per kilogram
    /// </summary>
    JK,

    /// <summary>
    /// megajoule per cubic metre
    /// </summary>
    JM,

    /// <summary>
    /// pipeline joint
    /// </summary>
    JNT,

    /// <summary>
    /// joule
    /// </summary>
    JOU,

    /// <summary>
    /// number of jewels
    /// </summary>
    JWL,

    /// <summary>
    /// ounce (US fluid) per hour
    /// </summary>
    K10,

    /// <summary>
    /// ounce (US fluid) per minute
    /// </summary>
    K11,

    /// <summary>
    /// ounce (US fluid) per second
    /// </summary>
    K12,

    /// <summary>
    /// foot per degree Fahrenheit
    /// </summary>
    K13,

    /// <summary>
    /// foot per hour
    /// </summary>
    K14,

    /// <summary>
    /// foot pound-force per hour
    /// </summary>
    K15,

    /// <summary>
    /// foot pound-force per minute
    /// </summary>
    K16,

    /// <summary>
    /// foot per psi
    /// </summary>
    K17,

    /// <summary>
    /// foot per second degree Fahrenheit
    /// </summary>
    K18,

    /// <summary>
    /// foot per second psi
    /// </summary>
    K19,

    /// <summary>
    /// kilovolt ampere reactive demand
    /// </summary>
    K2,

    /// <summary>
    /// reciprocal cubic foot
    /// </summary>
    K20,

    /// <summary>
    /// cubic foot per degree Fahrenheit
    /// </summary>
    K21,

    /// <summary>
    /// cubic foot per day
    /// </summary>
    K22,

    /// <summary>
    /// cubic foot per psi
    /// </summary>
    K23,

    /// <summary>
    /// gallon (UK) per day
    /// </summary>
    K26,

    /// <summary>
    /// gallon (UK) per hour
    /// </summary>
    K27,

    /// <summary>
    /// gallon (UK) per second
    /// </summary>
    K28,

    /// <summary>
    /// gallon (US liquid) per second
    /// </summary>
    K30,

    /// <summary>
    /// gram-force per square centimetre
    /// </summary>
    K31,

    /// <summary>
    /// gill (UK) per day
    /// </summary>
    K32,

    /// <summary>
    /// gill (UK) per hour
    /// </summary>
    K33,

    /// <summary>
    /// gill (UK) per minute
    /// </summary>
    K34,

    /// <summary>
    /// gill (UK) per second
    /// </summary>
    K35,

    /// <summary>
    /// gill (US) per day
    /// </summary>
    K36,

    /// <summary>
    /// gill (US) per hour
    /// </summary>
    K37,

    /// <summary>
    /// gill (US) per minute
    /// </summary>
    K38,

    /// <summary>
    /// gill (US) per second
    /// </summary>
    K39,

    /// <summary>
    /// grain per gallon (US)
    /// </summary>
    K41,

    /// <summary>
    /// horsepower (boiler)
    /// </summary>
    K42,

    /// <summary>
    /// horsepower (electric)
    /// </summary>
    K43,

    /// <summary>
    /// inch per degree Fahrenheit
    /// </summary>
    K45,

    /// <summary>
    /// inch per psi
    /// </summary>
    K46,

    /// <summary>
    /// inch per second degree Fahrenheit
    /// </summary>
    K47,

    /// <summary>
    /// inch per second psi
    /// </summary>
    K48,

    /// <summary>
    /// reciprocal cubic inch
    /// </summary>
    K49,

    /// <summary>
    /// kilobaud
    /// </summary>
    K50,

    /// <summary>
    /// kilocalorie (mean)
    /// </summary>
    K51,

    /// <summary>
    /// kilocalorie (international table) per hour metre degree Celsius
    /// </summary>
    K52,

    /// <summary>
    /// kilocalorie (thermochemical)
    /// </summary>
    K53,

    /// <summary>
    /// kilocalorie (thermochemical) per minute
    /// </summary>
    K54,

    /// <summary>
    /// kilocalorie (thermochemical) per second
    /// </summary>
    K55,

    /// <summary>
    /// kilomole per hour
    /// </summary>
    K58,

    /// <summary>
    /// kilomole per cubic metre kelvin
    /// </summary>
    K59,

    /// <summary>
    /// kilomole per cubic metre bar
    /// </summary>
    K60,

    /// <summary>
    /// kilomole per minute
    /// </summary>
    K61,

    /// <summary>
    /// litre per litre
    /// </summary>
    K62,

    /// <summary>
    /// reciprocal litre
    /// </summary>
    K63,

    /// <summary>
    /// pound (avoirdupois) per degree Fahrenheit
    /// </summary>
    K64,

    /// <summary>
    /// pound (avoirdupois) square foot
    /// </summary>
    K65,

    /// <summary>
    /// pound (avoirdupois) per day
    /// </summary>
    K66,

    /// <summary>
    /// pound per foot hour
    /// </summary>
    K67,

    /// <summary>
    /// pound per foot second
    /// </summary>
    K68,

    /// <summary>
    /// pound (avoirdupois) per cubic foot degree Fahrenheit
    /// </summary>
    K69,

    /// <summary>
    /// pound (avoirdupois) per cubic foot psi
    /// </summary>
    K70,

    /// <summary>
    /// pound (avoirdupois) per gallon (UK)
    /// </summary>
    K71,

    /// <summary>
    /// pound (avoirdupois) per hour degree Fahrenheit
    /// </summary>
    K73,

    /// <summary>
    /// pound (avoirdupois) per hour psi
    /// </summary>
    K74,

    /// <summary>
    /// pound (avoirdupois) per cubic inch degree Fahrenheit
    /// </summary>
    K75,

    /// <summary>
    /// pound (avoirdupois) per cubic inch psi
    /// </summary>
    K76,

    /// <summary>
    /// pound (avoirdupois) per psi
    /// </summary>
    K77,

    /// <summary>
    /// pound (avoirdupois) per minute
    /// </summary>
    K78,

    /// <summary>
    /// pound (avoirdupois) per minute degree Fahrenheit
    /// </summary>
    K79,

    /// <summary>
    /// pound (avoirdupois) per minute psi
    /// </summary>
    K80,

    /// <summary>
    /// pound (avoirdupois) per second
    /// </summary>
    K81,

    /// <summary>
    /// pound (avoirdupois) per second degree Fahrenheit
    /// </summary>
    K82,

    /// <summary>
    /// pound (avoirdupois) per second psi
    /// </summary>
    K83,

    /// <summary>
    /// pound per cubic yard
    /// </summary>
    K84,

    /// <summary>
    /// pound-force per square foot
    /// </summary>
    K85,

    /// <summary>
    /// pound-force per square inch degree Fahrenheit
    /// </summary>
    K86,

    /// <summary>
    /// psi cubic inch per second
    /// </summary>
    K87,

    /// <summary>
    /// psi litre per second
    /// </summary>
    K88,

    /// <summary>
    /// psi cubic metre per second
    /// </summary>
    K89,

    /// <summary>
    /// psi cubic yard per second
    /// </summary>
    K90,

    /// <summary>
    /// pound-force second per square foot
    /// </summary>
    K91,

    /// <summary>
    /// pound-force second per square inch
    /// </summary>
    K92,

    /// <summary>
    /// reciprocal psi
    /// </summary>
    K93,

    /// <summary>
    /// quart (UK liquid) per day
    /// </summary>
    K94,

    /// <summary>
    /// quart (UK liquid) per hour
    /// </summary>
    K95,

    /// <summary>
    /// quart (UK liquid) per minute
    /// </summary>
    K96,

    /// <summary>
    /// quart (UK liquid) per second
    /// </summary>
    K97,

    /// <summary>
    /// quart (US liquid) per day
    /// </summary>
    K98,

    /// <summary>
    /// quart (US liquid) per hour
    /// </summary>
    K99,

    /// <summary>
    /// cake
    /// </summary>
    KA,

    /// <summary>
    /// katal
    /// </summary>
    KAT,

    /// <summary>
    /// kilocharacter
    /// </summary>
    KB,

    /// <summary>
    /// kilobar
    /// </summary>
    KBA,

    /// <summary>
    /// kilogram of choline chloride
    /// </summary>
    KCC,

    /// <summary>
    /// kilogram drained net weight
    /// </summary>
    KDW,

    /// <summary>
    /// kelvin
    /// </summary>
    KEL,

    /// <summary>
    /// kilogram per second
    /// </summary>
    KGS,

    /// <summary>
    /// kilogram of hydrogen peroxide
    /// </summary>
    KHY,

    /// <summary>
    /// kilohertz
    /// </summary>
    KHZ,

    /// <summary>
    /// kilogram per millimetre width
    /// </summary>
    KI,

    /// <summary>
    /// kilogram, including container
    /// </summary>
    KIC,

    /// <summary>
    /// kilogram, including inner packaging
    /// </summary>
    KIP,

    /// <summary>
    /// kilosegment
    /// </summary>
    KJ,

    /// <summary>
    /// kilogram per metre
    /// </summary>
    KL,

    /// <summary>
    /// lactic dry material percentage
    /// </summary>
    KLK,

    /// <summary>
    /// kilolux
    /// </summary>
    KLX,

    /// <summary>
    /// kilogram of methylamine
    /// </summary>
    KMA,

    /// <summary>
    /// kilometre per hour
    /// </summary>
    KMH,

    /// <summary>
    /// square kilometre
    /// </summary>
    KMK,

    /// <summary>
    /// kilogram per cubic metre
    /// </summary>
    KMQ,

    /// <summary>
    /// kilogram of nitrogen
    /// </summary>
    KNI,

    /// <summary>
    /// kilonewton per square metre
    /// </summary>
    KNM,

    /// <summary>
    /// kilogram named substance
    /// </summary>
    KNS,

    /// <summary>
    /// knot
    /// </summary>
    KNT,

    /// <summary>
    /// milliequivalence caustic potash per gram of product
    /// </summary>
    KO,

    /// <summary>
    /// kilopascal
    /// </summary>
    KPA,

    /// <summary>
    /// kilogram of potassium hydroxide (caustic potash)
    /// </summary>
    KPH,

    /// <summary>
    /// kilogram of potassium oxide
    /// </summary>
    KPO,

    /// <summary>
    /// kilogram of phosphorus pentoxide (phosphoric anhydride)
    /// </summary>
    KPP,

    /// <summary>
    /// kiloroentgen
    /// </summary>
    KR,

    /// <summary>
    /// kilogram of substance 90 % dry
    /// </summary>
    KSD,

    /// <summary>
    /// kilogram of sodium hydroxide (caustic soda)
    /// </summary>
    KSH,

    /// <summary>
    /// kilotonne
    /// </summary>
    KTN,

    /// <summary>
    /// kilogram of uranium
    /// </summary>
    KUR,

    /// <summary>
    /// kilovolt - ampere
    /// </summary>
    KVA,

    /// <summary>
    /// kilovolt
    /// </summary>
    KVT,

    /// <summary>
    /// kilogram per millimetre
    /// </summary>
    KW,

    /// <summary>
    /// Kilowatt hour per normalized cubic metre
    /// </summary>
    KWN,

    /// <summary>
    /// kilogram of tungsten trioxide
    /// </summary>
    KWO,

    /// <summary>
    /// Kilowatt hour per standard cubic metre
    /// </summary>
    KWS,

    /// <summary>
    /// kilowatt year
    /// </summary>
    KWY,

    /// <summary>
    /// millilitre per kilogram
    /// </summary>
    KX,

    /// <summary>
    /// quart (US liquid) per minute
    /// </summary>
    L10,

    /// <summary>
    /// quart (US liquid) per second
    /// </summary>
    L11,

    /// <summary>
    /// metre per second kelvin
    /// </summary>
    L12,

    /// <summary>
    /// metre per second bar
    /// </summary>
    L13,

    /// <summary>
    /// square metre hour degree Celsius per kilocalorie (international table)
    /// </summary>
    L14,

    /// <summary>
    /// millipascal second per kelvin
    /// </summary>
    L15,

    /// <summary>
    /// millipascal second per bar
    /// </summary>
    L16,

    /// <summary>
    /// milligram per cubic metre kelvin
    /// </summary>
    L17,

    /// <summary>
    /// milligram per cubic metre bar
    /// </summary>
    L18,

    /// <summary>
    /// millilitre per litre
    /// </summary>
    L19,

    /// <summary>
    /// litre per minute
    /// </summary>
    L2,

    /// <summary>
    /// reciprocal cubic millimetre
    /// </summary>
    L20,

    /// <summary>
    /// cubic millimetre per cubic metre
    /// </summary>
    L21,

    /// <summary>
    /// mole per hour
    /// </summary>
    L23,

    /// <summary>
    /// mole per kilogram kelvin
    /// </summary>
    L24,

    /// <summary>
    /// mole per kilogram bar
    /// </summary>
    L25,

    /// <summary>
    /// mole per litre kelvin
    /// </summary>
    L26,

    /// <summary>
    /// mole per litre bar
    /// </summary>
    L27,

    /// <summary>
    /// mole per cubic metre kelvin
    /// </summary>
    L28,

    /// <summary>
    /// mole per cubic metre bar
    /// </summary>
    L29,

    /// <summary>
    /// mole per minute
    /// </summary>
    L30,

    /// <summary>
    /// milliroentgen aequivalent men
    /// </summary>
    L31,

    /// <summary>
    /// nanogram per kilogram
    /// </summary>
    L32,

    /// <summary>
    /// ounce (avoirdupois) per day
    /// </summary>
    L33,

    /// <summary>
    /// ounce (avoirdupois) per hour
    /// </summary>
    L34,

    /// <summary>
    /// ounce (avoirdupois) per minute
    /// </summary>
    L35,

    /// <summary>
    /// ounce (avoirdupois) per second
    /// </summary>
    L36,

    /// <summary>
    /// ounce (avoirdupois) per gallon (UK)
    /// </summary>
    L37,

    /// <summary>
    /// ounce (avoirdupois) per gallon (US)
    /// </summary>
    L38,

    /// <summary>
    /// ounce (avoirdupois) per cubic inch
    /// </summary>
    L39,

    /// <summary>
    /// ounce (avoirdupois)-force
    /// </summary>
    L40,

    /// <summary>
    /// ounce (avoirdupois)-force inch
    /// </summary>
    L41,

    /// <summary>
    /// picosiemens per metre
    /// </summary>
    L42,

    /// <summary>
    /// peck (UK)
    /// </summary>
    L43,

    /// <summary>
    /// peck (UK) per day
    /// </summary>
    L44,

    /// <summary>
    /// peck (UK) per hour
    /// </summary>
    L45,

    /// <summary>
    /// peck (UK) per minute
    /// </summary>
    L46,

    /// <summary>
    /// peck (UK) per second
    /// </summary>
    L47,

    /// <summary>
    /// peck (US dry) per day
    /// </summary>
    L48,

    /// <summary>
    /// peck (US dry) per hour
    /// </summary>
    L49,

    /// <summary>
    /// peck (US dry) per minute
    /// </summary>
    L50,

    /// <summary>
    /// peck (US dry) per second
    /// </summary>
    L51,

    /// <summary>
    /// psi per psi
    /// </summary>
    L52,

    /// <summary>
    /// pint (UK) per day
    /// </summary>
    L53,

    /// <summary>
    /// pint (UK) per hour
    /// </summary>
    L54,

    /// <summary>
    /// pint (UK) per minute
    /// </summary>
    L55,

    /// <summary>
    /// pint (UK) per second
    /// </summary>
    L56,

    /// <summary>
    /// pint (US liquid) per day
    /// </summary>
    L57,

    /// <summary>
    /// pint (US liquid) per hour
    /// </summary>
    L58,

    /// <summary>
    /// pint (US liquid) per minute
    /// </summary>
    L59,

    /// <summary>
    /// pint (US liquid) per second
    /// </summary>
    L60,

    /// <summary>
    /// slug per day
    /// </summary>
    L63,

    /// <summary>
    /// slug per foot second
    /// </summary>
    L64,

    /// <summary>
    /// slug per cubic foot
    /// </summary>
    L65,

    /// <summary>
    /// slug per hour
    /// </summary>
    L66,

    /// <summary>
    /// slug per minute
    /// </summary>
    L67,

    /// <summary>
    /// slug per second
    /// </summary>
    L68,

    /// <summary>
    /// tonne per kelvin
    /// </summary>
    L69,

    /// <summary>
    /// tonne per bar
    /// </summary>
    L70,

    /// <summary>
    /// tonne per day
    /// </summary>
    L71,

    /// <summary>
    /// tonne per day kelvin
    /// </summary>
    L72,

    /// <summary>
    /// tonne per day bar
    /// </summary>
    L73,

    /// <summary>
    /// tonne per hour kelvin
    /// </summary>
    L74,

    /// <summary>
    /// tonne per hour bar
    /// </summary>
    L75,

    /// <summary>
    /// tonne per cubic metre kelvin
    /// </summary>
    L76,

    /// <summary>
    /// tonne per cubic metre bar
    /// </summary>
    L77,

    /// <summary>
    /// tonne per minute
    /// </summary>
    L78,

    /// <summary>
    /// tonne per minute kelvin
    /// </summary>
    L79,

    /// <summary>
    /// tonne per minute bar
    /// </summary>
    L80,

    /// <summary>
    /// tonne per second
    /// </summary>
    L81,

    /// <summary>
    /// tonne per second kelvin
    /// </summary>
    L82,

    /// <summary>
    /// tonne per second bar
    /// </summary>
    L83,

    /// <summary>
    /// ton (UK shipping)
    /// </summary>
    L84,

    /// <summary>
    /// ton long per day
    /// </summary>
    L85,

    /// <summary>
    /// ton (US shipping)
    /// </summary>
    L86,

    /// <summary>
    /// ton short per degree Fahrenheit
    /// </summary>
    L87,

    /// <summary>
    /// ton short per day
    /// </summary>
    L88,

    /// <summary>
    /// ton short per hour degree Fahrenheit
    /// </summary>
    L89,

    /// <summary>
    /// ton short per hour psi
    /// </summary>
    L90,

    /// <summary>
    /// ton short per psi
    /// </summary>
    L91,

    /// <summary>
    /// ton (UK long) per cubic yard
    /// </summary>
    L92,

    /// <summary>
    /// ton (US short) per cubic yard
    /// </summary>
    L93,

    /// <summary>
    /// common year
    /// </summary>
    L95,

    /// <summary>
    /// sidereal year
    /// </summary>
    L96,

    /// <summary>
    /// yard per degree Fahrenheit
    /// </summary>
    L98,

    /// <summary>
    /// yard per psi
    /// </summary>
    L99,

    /// <summary>
    /// pound per cubic inch
    /// </summary>
    LA,

    /// <summary>
    /// lactose excess percentage
    /// </summary>
    LAC,

    /// <summary>
    /// troy pound (US)
    /// </summary>
    LBT,

    /// <summary>
    /// litre per day
    /// </summary>
    LD,

    /// <summary>
    /// leaf
    /// </summary>
    LEF,

    /// <summary>
    /// linear foot
    /// </summary>
    LF,

    /// <summary>
    /// labour hour
    /// </summary>
    LH,

    /// <summary>
    /// link
    /// </summary>
    LK,

    /// <summary>
    /// linear metre
    /// </summary>
    LM,

    /// <summary>
    /// lot [unit of procurement]
    /// </summary>
    LO,

    /// <summary>
    /// liquid pound
    /// </summary>
    LP,

    /// <summary>
    /// litre of pure alcohol
    /// </summary>
    LPA,

    /// <summary>
    /// layer
    /// </summary>
    LR,

    /// <summary>
    /// ton (UK) or long ton (US)
    /// </summary>
    LTN,

    /// <summary>
    /// metric ton, lubricating oil
    /// </summary>
    LUB,

    /// <summary>
    /// lumen
    /// </summary>
    LUM,

    /// <summary>
    /// linear yard
    /// </summary>
    LY,

    /// <summary>
    /// milligram per litre
    /// </summary>
    M1,

    /// <summary>
    /// reciprocal cubic yard
    /// </summary>
    M10,

    /// <summary>
    /// cubic yard per degree Fahrenheit
    /// </summary>
    M11,

    /// <summary>
    /// cubic yard per day
    /// </summary>
    M12,

    /// <summary>
    /// cubic yard per hour
    /// </summary>
    M13,

    /// <summary>
    /// cubic yard per psi
    /// </summary>
    M14,

    /// <summary>
    /// cubic yard per minute
    /// </summary>
    M15,

    /// <summary>
    /// cubic yard per second
    /// </summary>
    M16,

    /// <summary>
    /// kilohertz metre
    /// </summary>
    M17,

    /// <summary>
    /// gigahertz metre
    /// </summary>
    M18,

    /// <summary>
    /// Beaufort
    /// </summary>
    M19,

    /// <summary>
    /// reciprocal megakelvin or megakelvin to the power minus one
    /// </summary>
    M20,

    /// <summary>
    /// reciprocal kilovolt - ampere reciprocal hour
    /// </summary>
    M21,

    /// <summary>
    /// millilitre per square centimetre minute
    /// </summary>
    M22,

    /// <summary>
    /// newton per centimetre
    /// </summary>
    M23,

    /// <summary>
    /// ohm kilometre
    /// </summary>
    M24,

    /// <summary>
    /// percent per degree Celsius
    /// </summary>
    M25,

    /// <summary>
    /// gigaohm per metre
    /// </summary>
    M26,

    /// <summary>
    /// megahertz metre
    /// </summary>
    M27,

    /// <summary>
    /// kilogram per kilogram
    /// </summary>
    M29,

    /// <summary>
    /// reciprocal volt - ampere reciprocal second
    /// </summary>
    M30,

    /// <summary>
    /// kilogram per kilometre
    /// </summary>
    M31,

    /// <summary>
    /// pascal second per litre
    /// </summary>
    M32,

    /// <summary>
    /// millimole per litre
    /// </summary>
    M33,

    /// <summary>
    /// newton metre per square metre
    /// </summary>
    M34,

    /// <summary>
    /// millivolt - ampere
    /// </summary>
    M35,

    /// <summary>
    /// 30-day month
    /// </summary>
    M36,

    /// <summary>
    /// actual/360
    /// </summary>
    M37,

    /// <summary>
    /// kilometre per second squared
    /// </summary>
    M38,

    /// <summary>
    /// centimetre per second squared
    /// </summary>
    M39,

    /// <summary>
    /// monetary value
    /// </summary>
    M4,

    /// <summary>
    /// yard per second squared
    /// </summary>
    M40,

    /// <summary>
    /// millimetre per second squared
    /// </summary>
    M41,

    /// <summary>
    /// mile (statute mile) per second squared
    /// </summary>
    M42,

    /// <summary>
    /// mil
    /// </summary>
    M43,

    /// <summary>
    /// revolution
    /// </summary>
    M44,

    /// <summary>
    /// degree [unit of angle] per second squared
    /// </summary>
    M45,

    /// <summary>
    /// revolution per minute
    /// </summary>
    M46,

    /// <summary>
    /// circular mil
    /// </summary>
    M47,

    /// <summary>
    /// square mile (based on U.S. survey foot)
    /// </summary>
    M48,

    /// <summary>
    /// chain (based on U.S. survey foot)
    /// </summary>
    M49,

    /// <summary>
    /// furlong
    /// </summary>
    M50,

    /// <summary>
    /// foot (U.S. survey)
    /// </summary>
    M51,

    /// <summary>
    /// mile (based on U.S. survey foot)
    /// </summary>
    M52,

    /// <summary>
    /// metre per pascal
    /// </summary>
    M53,

    /// <summary>
    /// metre per radiant
    /// </summary>
    M55,

    /// <summary>
    /// shake
    /// </summary>
    M56,

    /// <summary>
    /// mile per minute
    /// </summary>
    M57,

    /// <summary>
    /// mile per second
    /// </summary>
    M58,

    /// <summary>
    /// metre per second pascal
    /// </summary>
    M59,

    /// <summary>
    /// metre per hour
    /// </summary>
    M60,

    /// <summary>
    /// inch per year
    /// </summary>
    M61,

    /// <summary>
    /// kilometre per second
    /// </summary>
    M62,

    /// <summary>
    /// inch per minute
    /// </summary>
    M63,

    /// <summary>
    /// yard per second
    /// </summary>
    M64,

    /// <summary>
    /// yard per minute
    /// </summary>
    M65,

    /// <summary>
    /// yard per hour
    /// </summary>
    M66,

    /// <summary>
    /// acre-foot (based on U.S. survey foot)
    /// </summary>
    M67,

    /// <summary>
    /// cubic mile (UK statute)
    /// </summary>
    M69,

    /// <summary>
    /// micro-inch
    /// </summary>
    M7,

    /// <summary>
    /// ton, register
    /// </summary>
    M70,

    /// <summary>
    /// cubic metre per pascal
    /// </summary>
    M71,

    /// <summary>
    /// bel
    /// </summary>
    M72,

    /// <summary>
    /// kilogram per cubic metre pascal
    /// </summary>
    M73,

    /// <summary>
    /// kilogram per pascal
    /// </summary>
    M74,

    /// <summary>
    /// kilopound-force
    /// </summary>
    M75,

    /// <summary>
    /// poundal
    /// </summary>
    M76,

    /// <summary>
    /// kilogram metre per second squared
    /// </summary>
    M77,

    /// <summary>
    /// pond
    /// </summary>
    M78,

    /// <summary>
    /// square foot per hour
    /// </summary>
    M79,

    /// <summary>
    /// stokes per pascal
    /// </summary>
    M80,

    /// <summary>
    /// square centimetre per second
    /// </summary>
    M81,

    /// <summary>
    /// square metre per second pascal
    /// </summary>
    M82,

    /// <summary>
    /// denier
    /// </summary>
    M83,

    /// <summary>
    /// pound per yard
    /// </summary>
    M84,

    /// <summary>
    /// ton, assay
    /// </summary>
    M85,

    /// <summary>
    /// pfund
    /// </summary>
    M86,

    /// <summary>
    /// kilogram per second pascal
    /// </summary>
    M87,

    /// <summary>
    /// tonne per month
    /// </summary>
    M88,

    /// <summary>
    /// tonne per year
    /// </summary>
    M89,

    /// <summary>
    /// million Btu per 1000 cubic foot
    /// </summary>
    M9,

    /// <summary>
    /// kilopound per hour
    /// </summary>
    M90,

    /// <summary>
    /// pound per pound
    /// </summary>
    M91,

    /// <summary>
    /// pound-force foot
    /// </summary>
    M92,

    /// <summary>
    /// newton metre per radian
    /// </summary>
    M93,

    /// <summary>
    /// kilogram metre
    /// </summary>
    M94,

    /// <summary>
    /// poundal foot
    /// </summary>
    M95,

    /// <summary>
    /// poundal inch
    /// </summary>
    M96,

    /// <summary>
    /// dyne metre
    /// </summary>
    M97,

    /// <summary>
    /// kilogram centimetre per second
    /// </summary>
    M98,

    /// <summary>
    /// gram centimetre per second
    /// </summary>
    M99,

    /// <summary>
    /// megalitre
    /// </summary>
    MAL,

    /// <summary>
    /// megametre
    /// </summary>
    MAM,

    /// <summary>
    /// megavar
    /// </summary>
    MAR,

    /// <summary>
    /// thousand standard brick equivalent
    /// </summary>
    MBE,

    /// <summary>
    /// thousand board foot
    /// </summary>
    MBF,

    /// <summary>
    /// air dry metric ton
    /// </summary>
    MD,

    /// <summary>
    /// megahertz
    /// </summary>
    MHZ,

    /// <summary>
    /// square mile (statute mile)
    /// </summary>
    MIK,

    /// <summary>
    /// thousand
    /// </summary>
    MIL,

    /// <summary>
    /// million
    /// </summary>
    MIO,

    /// <summary>
    /// million international unit
    /// </summary>
    MIU,

    /// <summary>
    /// milliard
    /// </summary>
    MLD,

    /// <summary>
    /// kilogram, dry weight
    /// </summary>
    MND,

    /// <summary>
    /// Mega Joule per Normalised cubic Metre
    /// </summary>
    MNJ,

    /// <summary>
    /// megapascal
    /// </summary>
    MPA,

    /// <summary>
    /// Metre Day
    /// </summary>
    MRD,

    /// <summary>
    /// Metre Month
    /// </summary>
    MRM,

    /// <summary>
    /// Metre Week
    /// </summary>
    MRW,

    /// <summary>
    /// metre per second squared
    /// </summary>
    MSK,

    /// <summary>
    /// metre per second
    /// </summary>
    MTS,

    /// <summary>
    /// milihertz
    /// </summary>
    MTZ,

    /// <summary>
    /// megavolt - ampere
    /// </summary>
    MVA,

    /// <summary>
    /// pen calorie
    /// </summary>
    N1,

    /// <summary>
    /// pound foot per second
    /// </summary>
    N10,

    /// <summary>
    /// pound inch per second
    /// </summary>
    N11,

    /// <summary>
    /// Pferdestaerke
    /// </summary>
    N12,

    /// <summary>
    /// centimetre of mercury (0 ºC)
    /// </summary>
    N13,

    /// <summary>
    /// centimetre of water (4 ºC)
    /// </summary>
    N14,

    /// <summary>
    /// foot of water (39.2 ºF)
    /// </summary>
    N15,

    /// <summary>
    /// inch of mercury (32 ºF)
    /// </summary>
    N16,

    /// <summary>
    /// inch of mercury (60 ºF)
    /// </summary>
    N17,

    /// <summary>
    /// inch of water (39.2 ºF)
    /// </summary>
    N18,

    /// <summary>
    /// inch of water (60 ºF)
    /// </summary>
    N19,

    /// <summary>
    /// kip per square inch
    /// </summary>
    N20,

    /// <summary>
    /// poundal per square foot
    /// </summary>
    N21,

    /// <summary>
    /// ounce (avoirdupois) per square inch
    /// </summary>
    N22,

    /// <summary>
    /// conventional metre of water
    /// </summary>
    N23,

    /// <summary>
    /// gram per square millimetre
    /// </summary>
    N24,

    /// <summary>
    /// pound per square yard
    /// </summary>
    N25,

    /// <summary>
    /// poundal per square inch
    /// </summary>
    N26,

    /// <summary>
    /// foot to the fourth power
    /// </summary>
    N27,

    /// <summary>
    /// cubic decimetre per kilogram
    /// </summary>
    N28,

    /// <summary>
    /// cubic foot per pound
    /// </summary>
    N29,

    /// <summary>
    /// print point
    /// </summary>
    N3,

    /// <summary>
    /// cubic inch per pound
    /// </summary>
    N30,

    /// <summary>
    /// kilonewton per metre
    /// </summary>
    N31,

    /// <summary>
    /// poundal per inch
    /// </summary>
    N32,

    /// <summary>
    /// pound-force per yard
    /// </summary>
    N33,

    /// <summary>
    /// poundal second per square foot
    /// </summary>
    N34,

    /// <summary>
    /// poise per pascal
    /// </summary>
    N35,

    /// <summary>
    /// newton second per square metre
    /// </summary>
    N36,

    /// <summary>
    /// kilogram per metre second
    /// </summary>
    N37,

    /// <summary>
    /// kilogram per metre minute
    /// </summary>
    N38,

    /// <summary>
    /// kilogram per metre day
    /// </summary>
    N39,

    /// <summary>
    /// kilogram per metre hour
    /// </summary>
    N40,

    /// <summary>
    /// gram per centimetre second
    /// </summary>
    N41,

    /// <summary>
    /// poundal second per square inch
    /// </summary>
    N42,

    /// <summary>
    /// pound per foot minute
    /// </summary>
    N43,

    /// <summary>
    /// pound per foot day
    /// </summary>
    N44,

    /// <summary>
    /// cubic metre per second pascal
    /// </summary>
    N45,

    /// <summary>
    /// foot poundal
    /// </summary>
    N46,

    /// <summary>
    /// inch poundal
    /// </summary>
    N47,

    /// <summary>
    /// watt per square centimetre
    /// </summary>
    N48,

    /// <summary>
    /// watt per square inch
    /// </summary>
    N49,

    /// <summary>
    /// British thermal unit (international table) per square foot hour
    /// </summary>
    N50,

    /// <summary>
    /// British thermal unit (thermochemical) per square foot hour
    /// </summary>
    N51,

    /// <summary>
    /// British thermal unit (thermochemical) per square foot minute
    /// </summary>
    N52,

    /// <summary>
    /// British thermal unit (international table) per square foot second
    /// </summary>
    N53,

    /// <summary>
    /// British thermal unit (thermochemical) per square foot second
    /// </summary>
    N54,

    /// <summary>
    /// British thermal unit (international table) per square inch second
    /// </summary>
    N55,

    /// <summary>
    /// calorie (thermochemical) per square centimetre minute
    /// </summary>
    N56,

    /// <summary>
    /// calorie (thermochemical) per square centimetre second
    /// </summary>
    N57,

    /// <summary>
    /// British thermal unit (international table) per cubic foot
    /// </summary>
    N58,

    /// <summary>
    /// British thermal unit (thermochemical) per cubic foot
    /// </summary>
    N59,

    /// <summary>
    /// British thermal unit (international table) per degree Fahrenheit
    /// </summary>
    N60,

    /// <summary>
    /// British thermal unit (thermochemical) per degree Fahrenheit
    /// </summary>
    N61,

    /// <summary>
    /// British thermal unit (international table) per degree Rankine
    /// </summary>
    N62,

    /// <summary>
    /// British thermal unit (thermochemical) per degree Rankine
    /// </summary>
    N63,

    /// <summary>
    /// British thermal unit (thermochemical) per pound degree Rankine
    /// </summary>
    N64,

    /// <summary>
    /// kilocalorie (international table) per gram kelvin
    /// </summary>
    N65,

    /// <summary>
    /// British thermal unit (39 ºF)
    /// </summary>
    N66,

    /// <summary>
    /// British thermal unit (59 ºF)
    /// </summary>
    N67,

    /// <summary>
    /// British thermal unit (60 ºF)
    /// </summary>
    N68,

    /// <summary>
    /// calorie (20 ºC)
    /// </summary>
    N69,

    /// <summary>
    /// quad (1015 BtuIT)
    /// </summary>
    N70,

    /// <summary>
    /// therm (EC)
    /// </summary>
    N71,

    /// <summary>
    /// therm (U.S.)
    /// </summary>
    N72,

    /// <summary>
    /// British thermal unit (thermochemical) per pound
    /// </summary>
    N73,

    /// <summary>
    /// British thermal unit (international table) per hour square foot degree Fahrenheit
    /// </summary>
    N74,

    /// <summary>
    /// British thermal unit (thermochemical) per hour square foot degree Fahrenheit
    /// </summary>
    N75,

    /// <summary>
    /// British thermal unit (international table) per second square foot degree Fahrenheit
    /// </summary>
    N76,

    /// <summary>
    /// British thermal unit (thermochemical) per second square foot degree Fahrenheit
    /// </summary>
    N77,

    /// <summary>
    /// kilowatt per square metre kelvin
    /// </summary>
    N78,

    /// <summary>
    /// kelvin per pascal
    /// </summary>
    N79,

    /// <summary>
    /// watt per metre degree Celsius
    /// </summary>
    N80,

    /// <summary>
    /// kilowatt per metre kelvin
    /// </summary>
    N81,

    /// <summary>
    /// kilowatt per metre degree Celsius
    /// </summary>
    N82,

    /// <summary>
    /// metre per degree Celcius metre
    /// </summary>
    N83,

    /// <summary>
    /// degree Fahrenheit hour per British thermal unit (international table)
    /// </summary>
    N84,

    /// <summary>
    /// degree Fahrenheit hour per British thermal unit (thermochemical)
    /// </summary>
    N85,

    /// <summary>
    /// degree Fahrenheit second per British thermal unit (international table)
    /// </summary>
    N86,

    /// <summary>
    /// degree Fahrenheit second per British thermal unit (thermochemical)
    /// </summary>
    N87,

    /// <summary>
    /// degree Fahrenheit hour square foot per British thermal unit (international table) inch
    /// </summary>
    N88,

    /// <summary>
    /// degree Fahrenheit hour square foot per British thermal unit (thermochemical) inch
    /// </summary>
    N89,

    /// <summary>
    /// kilofarad
    /// </summary>
    N90,

    /// <summary>
    /// reciprocal joule
    /// </summary>
    N91,

    /// <summary>
    /// picosiemens
    /// </summary>
    N92,

    /// <summary>
    /// ampere per pascal
    /// </summary>
    N93,

    /// <summary>
    /// franklin
    /// </summary>
    N94,

    /// <summary>
    /// ampere minute
    /// </summary>
    N95,

    /// <summary>
    /// biot
    /// </summary>
    N96,

    /// <summary>
    /// gilbert
    /// </summary>
    N97,

    /// <summary>
    /// volt per pascal
    /// </summary>
    N98,

    /// <summary>
    /// picovolt
    /// </summary>
    N99,

    /// <summary>
    /// milligram per kilogram
    /// </summary>
    NA,

    /// <summary>
    /// number of cells
    /// </summary>
    NCL,

    /// <summary>
    /// newton
    /// </summary>
    NEW,

    /// <summary>
    /// message
    /// </summary>
    NF,

    /// <summary>
    /// nil
    /// </summary>
    NIL,

    /// <summary>
    /// number of international units
    /// </summary>
    NIU,

    /// <summary>
    /// load
    /// </summary>
    NL,

    /// <summary>
    /// Normalised cubic metre
    /// </summary>
    NM3,

    /// <summary>
    /// nautical mile
    /// </summary>
    NMI,

    /// <summary>
    /// number of parts
    /// </summary>
    NPT,

    /// <summary>
    /// net ton
    /// </summary>
    NT,

    /// <summary>
    /// Nephelometric turbidity unit
    /// </summary>
    NTU,

    /// <summary>
    /// newton metre
    /// </summary>
    NU,

    /// <summary>
    /// part per thousand
    /// </summary>
    NX,

    /// <summary>
    /// panel
    /// </summary>
    OA,

    /// <summary>
    /// ozone depletion equivalent
    /// </summary>
    ODE,

    /// <summary>
    /// ODS Grams
    /// </summary>
    ODG,

    /// <summary>
    /// ODS Kilograms
    /// </summary>
    ODK,

    /// <summary>
    /// ODS Milligrams
    /// </summary>
    ODM,

    /// <summary>
    /// ohm
    /// </summary>
    OHM,

    /// <summary>
    /// ounce per square yard
    /// </summary>
    ON,

    /// <summary>
    /// ounce (avoirdupois)
    /// </summary>
    ONZ,

    /// <summary>
    /// oscillations per minute
    /// </summary>
    OPM,

    /// <summary>
    /// overtime hour
    /// </summary>
    OT,

    /// <summary>
    /// fluid ounce (US)
    /// </summary>
    OZA,

    /// <summary>
    /// fluid ounce (UK)
    /// </summary>
    OZI,

    /// <summary>
    /// coulomb per metre
    /// </summary>
    P10,

    /// <summary>
    /// kiloweber
    /// </summary>
    P11,

    /// <summary>
    /// gamma
    /// </summary>
    P12,

    /// <summary>
    /// kilotesla
    /// </summary>
    P13,

    /// <summary>
    /// joule per second
    /// </summary>
    P14,

    /// <summary>
    /// joule per minute
    /// </summary>
    P15,

    /// <summary>
    /// joule per hour
    /// </summary>
    P16,

    /// <summary>
    /// joule per day
    /// </summary>
    P17,

    /// <summary>
    /// kilojoule per second
    /// </summary>
    P18,

    /// <summary>
    /// kilojoule per minute
    /// </summary>
    P19,

    /// <summary>
    /// pound per foot
    /// </summary>
    P2,

    /// <summary>
    /// kilojoule per hour
    /// </summary>
    P20,

    /// <summary>
    /// kilojoule per day
    /// </summary>
    P21,

    /// <summary>
    /// nanoohm
    /// </summary>
    P22,

    /// <summary>
    /// ohm circular-mil per foot
    /// </summary>
    P23,

    /// <summary>
    /// kilohenry
    /// </summary>
    P24,

    /// <summary>
    /// lumen per square foot
    /// </summary>
    P25,

    /// <summary>
    /// phot
    /// </summary>
    P26,

    /// <summary>
    /// footcandle
    /// </summary>
    P27,

    /// <summary>
    /// candela per square inch
    /// </summary>
    P28,

    /// <summary>
    /// footlambert
    /// </summary>
    P29,

    /// <summary>
    /// lambert
    /// </summary>
    P30,

    /// <summary>
    /// stilb
    /// </summary>
    P31,

    /// <summary>
    /// candela per square foot
    /// </summary>
    P32,

    /// <summary>
    /// kilocandela
    /// </summary>
    P33,

    /// <summary>
    /// millicandela
    /// </summary>
    P34,

    /// <summary>
    /// Hefner-Kerze
    /// </summary>
    P35,

    /// <summary>
    /// international candle
    /// </summary>
    P36,

    /// <summary>
    /// British thermal unit (international table) per square foot
    /// </summary>
    P37,

    /// <summary>
    /// British thermal unit (thermochemical) per square foot
    /// </summary>
    P38,

    /// <summary>
    /// calorie (thermochemical) per square centimetre
    /// </summary>
    P39,

    /// <summary>
    /// langley
    /// </summary>
    P40,

    /// <summary>
    /// decade (logarithmic)
    /// </summary>
    P41,

    /// <summary>
    /// pascal squared second
    /// </summary>
    P42,

    /// <summary>
    /// bel per metre
    /// </summary>
    P43,

    /// <summary>
    /// pound mole
    /// </summary>
    P44,

    /// <summary>
    /// pound mole per second
    /// </summary>
    P45,

    /// <summary>
    /// pound mole per minute
    /// </summary>
    P46,

    /// <summary>
    /// kilomole per kilogram
    /// </summary>
    P47,

    /// <summary>
    /// pound mole per pound
    /// </summary>
    P48,

    /// <summary>
    /// newton square metre per ampere
    /// </summary>
    P49,

    /// <summary>
    /// five pack
    /// </summary>
    P5,

    /// <summary>
    /// weber metre
    /// </summary>
    P50,

    /// <summary>
    /// mol per kilogram pascal
    /// </summary>
    P51,

    /// <summary>
    /// mol per cubic metre pascal
    /// </summary>
    P52,

    /// <summary>
    /// unit pole
    /// </summary>
    P53,

    /// <summary>
    /// milligray per second
    /// </summary>
    P54,

    /// <summary>
    /// microgray per second
    /// </summary>
    P55,

    /// <summary>
    /// nanogray per second
    /// </summary>
    P56,

    /// <summary>
    /// gray per minute
    /// </summary>
    P57,

    /// <summary>
    /// milligray per minute
    /// </summary>
    P58,

    /// <summary>
    /// microgray per minute
    /// </summary>
    P59,

    /// <summary>
    /// nanogray per minute
    /// </summary>
    P60,

    /// <summary>
    /// gray per hour
    /// </summary>
    P61,

    /// <summary>
    /// milligray per hour
    /// </summary>
    P62,

    /// <summary>
    /// microgray per hour
    /// </summary>
    P63,

    /// <summary>
    /// nanogray per hour
    /// </summary>
    P64,

    /// <summary>
    /// sievert per second
    /// </summary>
    P65,

    /// <summary>
    /// millisievert per second
    /// </summary>
    P66,

    /// <summary>
    /// microsievert per second
    /// </summary>
    P67,

    /// <summary>
    /// nanosievert per second
    /// </summary>
    P68,

    /// <summary>
    /// rem per second
    /// </summary>
    P69,

    /// <summary>
    /// sievert per hour
    /// </summary>
    P70,

    /// <summary>
    /// millisievert per hour
    /// </summary>
    P71,

    /// <summary>
    /// microsievert per hour
    /// </summary>
    P72,

    /// <summary>
    /// nanosievert per hour
    /// </summary>
    P73,

    /// <summary>
    /// sievert per minute
    /// </summary>
    P74,

    /// <summary>
    /// millisievert per minute
    /// </summary>
    P75,

    /// <summary>
    /// microsievert per minute
    /// </summary>
    P76,

    /// <summary>
    /// nanosievert per minute
    /// </summary>
    P77,

    /// <summary>
    /// reciprocal square inch
    /// </summary>
    P78,

    /// <summary>
    /// pascal square metre per kilogram
    /// </summary>
    P79,

    /// <summary>
    /// millipascal per metre
    /// </summary>
    P80,

    /// <summary>
    /// kilopascal per metre
    /// </summary>
    P81,

    /// <summary>
    /// hectopascal per metre
    /// </summary>
    P82,

    /// <summary>
    /// standard atmosphere per metre
    /// </summary>
    P83,

    /// <summary>
    /// technical atmosphere per metre
    /// </summary>
    P84,

    /// <summary>
    /// torr per metre
    /// </summary>
    P85,

    /// <summary>
    /// psi per inch
    /// </summary>
    P86,

    /// <summary>
    /// cubic metre per second square metre
    /// </summary>
    P87,

    /// <summary>
    /// rhe
    /// </summary>
    P88,

    /// <summary>
    /// pound-force foot per inch
    /// </summary>
    P89,

    /// <summary>
    /// pound-force inch per inch
    /// </summary>
    P90,

    /// <summary>
    /// perm (0 ºC)
    /// </summary>
    P91,

    /// <summary>
    /// perm (23 ºC)
    /// </summary>
    P92,

    /// <summary>
    /// byte per second
    /// </summary>
    P93,

    /// <summary>
    /// kilobyte per second
    /// </summary>
    P94,

    /// <summary>
    /// megabyte per second
    /// </summary>
    P95,

    /// <summary>
    /// reciprocal volt
    /// </summary>
    P96,

    /// <summary>
    /// reciprocal radian
    /// </summary>
    P97,

    /// <summary>
    /// pascal to the power sum of stoichiometric numbers
    /// </summary>
    P98,

    /// <summary>
    /// mole per cubiv metre to the power sum of stoichiometric numbers
    /// </summary>
    P99,

    /// <summary>
    /// pascal
    /// </summary>
    PAL,

    /// <summary>
    /// pad
    /// </summary>
    PD,

    /// <summary>
    /// proof litre
    /// </summary>
    PFL,

    /// <summary>
    /// proof gallon
    /// </summary>
    PGL,

    /// <summary>
    /// pitch
    /// </summary>
    PI,

    /// <summary>
    /// degree Plato
    /// </summary>
    PLA,

    /// <summary>
    /// pound per inch of length
    /// </summary>
    PO,

    /// <summary>
    /// page per inch
    /// </summary>
    PQ,

    /// <summary>
    /// pound-force per square inch
    /// </summary>
    PS,

    /// <summary>
    /// dry pint (US)
    /// </summary>
    PTD,

    /// <summary>
    /// pint (UK)
    /// </summary>
    PTI,

    /// <summary>
    /// liquid pint (US)
    /// </summary>
    PTL,

    /// <summary>
    /// joule per tesla
    /// </summary>
    Q10,

    /// <summary>
    /// erlang
    /// </summary>
    Q11,

    /// <summary>
    /// octet
    /// </summary>
    Q12,

    /// <summary>
    /// octet per second
    /// </summary>
    Q13,

    /// <summary>
    /// shannon
    /// </summary>
    Q14,

    /// <summary>
    /// hartley
    /// </summary>
    Q15,

    /// <summary>
    /// natural unit of information
    /// </summary>
    Q16,

    /// <summary>
    /// shannon per second
    /// </summary>
    Q17,

    /// <summary>
    /// hartley per second
    /// </summary>
    Q18,

    /// <summary>
    /// natural unit of information per second
    /// </summary>
    Q19,

    /// <summary>
    /// second per kilogramm
    /// </summary>
    Q20,

    /// <summary>
    /// watt square metre
    /// </summary>
    Q21,

    /// <summary>
    /// second per radian cubic metre
    /// </summary>
    Q22,

    /// <summary>
    /// weber to the power minus one
    /// </summary>
    Q23,

    /// <summary>
    /// reciprocal inch
    /// </summary>
    Q24,

    /// <summary>
    /// dioptre
    /// </summary>
    Q25,

    /// <summary>
    /// one per one
    /// </summary>
    Q26,

    /// <summary>
    /// newton metre per metre
    /// </summary>
    Q27,

    /// <summary>
    /// kilogram per square metre pascal second
    /// </summary>
    Q28,

    /// <summary>
    /// microgram per hectogram
    /// </summary>
    Q29,

    /// <summary>
    /// pH (potential of Hydrogen)
    /// </summary>
    Q30,

    /// <summary>
    /// kilojoule per gram
    /// </summary>
    Q31,

    /// <summary>
    /// femtolitre
    /// </summary>
    Q32,

    /// <summary>
    /// picolitre
    /// </summary>
    Q33,

    /// <summary>
    /// nanolitre
    /// </summary>
    Q34,

    /// <summary>
    /// megawatts per minute
    /// </summary>
    Q35,

    /// <summary>
    /// square metre per cubic metre
    /// </summary>
    Q36,

    /// <summary>
    /// Standard cubic metre per day
    /// </summary>
    Q37,

    /// <summary>
    /// Standard cubic metre per hour
    /// </summary>
    Q38,

    /// <summary>
    /// Normalized cubic metre per day
    /// </summary>
    Q39,

    /// <summary>
    /// Normalized cubic metre per hour
    /// </summary>
    Q40,

    /// <summary>
    /// Joule per normalised cubic metre
    /// </summary>
    Q41,

    /// <summary>
    /// Joule per standard cubic metre
    /// </summary>
    Q42,

    /// <summary>
    /// meal
    /// </summary>
    Q3,

    /// <summary>
    /// page - facsimile
    /// </summary>
    QA,

    /// <summary>
    /// quire
    /// </summary>
    QR,

    /// <summary>
    /// dry quart (US)
    /// </summary>
    QTD,

    /// <summary>
    /// quart (UK)
    /// </summary>
    QTI,

    /// <summary>
    /// liquid quart (US)
    /// </summary>
    QTL,

    /// <summary>
    /// quarter (UK)
    /// </summary>
    QTR,

    /// <summary>
    /// pica
    /// </summary>
    R1,

    /// <summary>
    /// thousand cubic metre
    /// </summary>
    R9,

    /// <summary>
    /// running or operating hour
    /// </summary>
    RH,

    /// <summary>
    /// room
    /// </summary>
    ROM,

    /// <summary>
    /// pound per ream
    /// </summary>
    RP,

    /// <summary>
    /// revolutions per minute
    /// </summary>
    RPM,

    /// <summary>
    /// revolutions per second
    /// </summary>
    RPS,

    /// <summary>
    /// revenue ton mile
    /// </summary>
    RT,

    /// <summary>
    /// square foot per second
    /// </summary>
    S3,

    /// <summary>
    /// square metre per second
    /// </summary>
    S4,

    /// <summary>
    /// score
    /// </summary>
    SCO,

    /// <summary>
    /// scruple
    /// </summary>
    SCR,

    /// <summary>
    /// segment
    /// </summary>
    SG,

    /// <summary>
    /// siemens
    /// </summary>
    SIE,

    /// <summary>
    /// Standard cubic metre
    /// </summary>
    SM3,

    /// <summary>
    /// mile (statute mile)
    /// </summary>
    SMI,

    /// <summary>
    /// square
    /// </summary>
    SQ,

    /// <summary>
    /// square, roofing
    /// </summary>
    SQR,

    /// <summary>
    /// strip
    /// </summary>
    SR,

    /// <summary>
    /// stick
    /// </summary>
    STC,

    /// <summary>
    /// stone (UK)
    /// </summary>
    STI,

    /// <summary>
    /// stick, cigarette
    /// </summary>
    STK,

    /// <summary>
    /// standard litre
    /// </summary>
    STL,

    /// <summary>
    /// ton (US) or short ton (UK/US)
    /// </summary>
    STN,

    /// <summary>
    /// straw
    /// </summary>
    STW,

    /// <summary>
    /// skein
    /// </summary>
    SW,

    /// <summary>
    /// shipment
    /// </summary>
    SX,

    /// <summary>
    /// syringe
    /// </summary>
    SYR,

    /// <summary>
    /// telecommunication line in service
    /// </summary>
    T0,

    /// <summary>
    /// kiloampere hour (thousand ampere hour)
    /// </summary>
    TAH,

    /// <summary>
    /// total acid number
    /// </summary>
    TAN,

    /// <summary>
    /// thousand square inch
    /// </summary>
    TI,

    /// <summary>
    /// metric ton, including container
    /// </summary>
    TIC,

    /// <summary>
    /// metric ton, including inner packaging
    /// </summary>
    TIP,

    /// <summary>
    /// tonne kilometre
    /// </summary>
    TKM,

    /// <summary>
    /// kilogram of imported meat, less offal
    /// </summary>
    TMS,

    /// <summary>
    /// teeth per inch
    /// </summary>
    TPI,

    /// <summary>
    /// ten pair
    /// </summary>
    TPR,

    /// <summary>
    /// thousand cubic metre per day
    /// </summary>
    TQD,

    /// <summary>
    /// trillion (EUR)
    /// </summary>
    TRL,

    /// <summary>
    /// ten set
    /// </summary>
    TST,

    /// <summary>
    /// ten thousand sticks
    /// </summary>
    TTS,

    /// <summary>
    /// treatment
    /// </summary>
    U1,

    /// <summary>
    /// tablet
    /// </summary>
    U2,

    /// <summary>
    /// telecommunication line in service average
    /// </summary>
    UB,

    /// <summary>
    /// telecommunication port
    /// </summary>
    UC,

    /// <summary>
    /// volt - ampere per kilogram
    /// </summary>
    VA,

    /// <summary>
    /// volt
    /// </summary>
    VLT,

    /// <summary>
    /// percent volume
    /// </summary>
    VP,

    /// <summary>
    /// wet kilo
    /// </summary>
    W2,

    /// <summary>
    /// watt per kilogram
    /// </summary>
    WA,

    /// <summary>
    /// wet pound
    /// </summary>
    WB,

    /// <summary>
    /// cord
    /// </summary>
    WCD,

    /// <summary>
    /// wet ton
    /// </summary>
    WE,

    /// <summary>
    /// weber
    /// </summary>
    WEB,

    /// <summary>
    /// wine gallon
    /// </summary>
    WG,

    /// <summary>
    /// watt hour
    /// </summary>
    WHR,

    /// <summary>
    /// working month
    /// </summary>
    WM,

    /// <summary>
    /// standard
    /// </summary>
    WSD,

    /// <summary>
    /// watt
    /// </summary>
    WTT,

    /// <summary>
    /// Gunter&apos;s chain
    /// </summary>
    X1,

    /// <summary>
    /// square yard
    /// </summary>
    YDK,

    /// <summary>
    /// cubic yard
    /// </summary>
    YDQ,

    /// <summary>
    /// yard
    /// </summary>
    YRD,

    /// <summary>
    /// hanging container
    /// </summary>
    Z11,

    /// <summary>
    /// Drum, steel
    /// </summary>
    X1A,

    /// <summary>
    /// Drum, aluminium
    /// </summary>
    X1B,

    /// <summary>
    /// Drum, plywood
    /// </summary>
    X1D,

    /// <summary>
    /// Container, flexible
    /// </summary>
    X1F,

    /// <summary>
    /// Drum, fibre
    /// </summary>
    X1G,

    /// <summary>
    /// Drum, wooden
    /// </summary>
    X1W,

    /// <summary>
    /// Barrel, wooden
    /// </summary>
    X2C,

    /// <summary>
    /// Jerrican, steel
    /// </summary>
    X3A,

    /// <summary>
    /// Jerrican, plastic
    /// </summary>
    X3H,

    /// <summary>
    /// Bag, super bulk
    /// </summary>
    X43,

    /// <summary>
    /// Bag, polybag
    /// </summary>
    X44,

    /// <summary>
    /// Box, steel
    /// </summary>
    X4A,

    /// <summary>
    /// Box, aluminium
    /// </summary>
    X4B,

    /// <summary>
    /// Box, natural wood
    /// </summary>
    X4C,

    /// <summary>
    /// Box, plywood
    /// </summary>
    X4D,

    /// <summary>
    /// Box, reconstituted wood
    /// </summary>
    X4F,

    /// <summary>
    /// Box, fibreboard
    /// </summary>
    X4G,

    /// <summary>
    /// Box, plastic
    /// </summary>
    X4H,

    /// <summary>
    /// Bag, woven plastic
    /// </summary>
    X5H,

    /// <summary>
    /// Bag, textile
    /// </summary>
    X5L,

    /// <summary>
    /// Bag, paper
    /// </summary>
    X5M,

    /// <summary>
    /// Composite packaging, plastic receptacle
    /// </summary>
    X6H,

    /// <summary>
    /// Composite packaging, glass receptacle
    /// </summary>
    X6P,

    /// <summary>
    /// Case, car
    /// </summary>
    X7A,

    /// <summary>
    /// Case, wooden
    /// </summary>
    X7B,

    /// <summary>
    /// Crate, wooden
    /// </summary>
    X8B,

    /// <summary>
    /// Bundle, wooden
    /// </summary>
    X8C,

    /// <summary>
    /// Intermediate bulk container, rigid plastic
    /// </summary>
    XAA,

    /// <summary>
    /// Receptacle, fibre
    /// </summary>
    XAB,

    /// <summary>
    /// Receptacle, paper
    /// </summary>
    XAC,

    /// <summary>
    /// Receptacle, wooden
    /// </summary>
    XAD,

    /// <summary>
    /// Aerosol
    /// </summary>
    XAE,

    /// <summary>
    /// Pallet, modular, collars 80cms * 60cms
    /// </summary>
    XAF,

    /// <summary>
    /// Pallet, shrinkwrapped
    /// </summary>
    XAG,

    /// <summary>
    /// Pallet, 100cms * 110cms
    /// </summary>
    XAH,

    /// <summary>
    /// Clamshell
    /// </summary>
    XAI,

    /// <summary>
    /// Cone
    /// </summary>
    XAJ,

    /// <summary>
    /// Ball
    /// </summary>
    XAL,

    /// <summary>
    /// Atomizer
    /// </summary>
    XAT,

    /// <summary>
    /// Capsule
    /// </summary>
    XAV,

    /// <summary>
    /// Belt
    /// </summary>
    XB4,

    /// <summary>
    /// Bobbin
    /// </summary>
    XBB,

    /// <summary>
    /// Bunch
    /// </summary>
    XBH,

    /// <summary>
    /// Bin
    /// </summary>
    XBI,

    /// <summary>
    /// Bale, compressed
    /// </summary>
    XBL,

    /// <summary>
    /// Basin
    /// </summary>
    XBM,

    /// <summary>
    /// Bale, non-compressed
    /// </summary>
    XBN,

    /// <summary>
    /// Balloon, protected
    /// </summary>
    XBP,

    /// <summary>
    /// Bottle, protected cylindrical
    /// </summary>
    XBQ,

    /// <summary>
    /// Bar
    /// </summary>
    XBR,

    /// <summary>
    /// Bottle, non-protected, bulbous
    /// </summary>
    XBS,

    /// <summary>
    /// Bolt
    /// </summary>
    XBT,

    /// <summary>
    /// Butt
    /// </summary>
    XBU,

    /// <summary>
    /// Bottle, protected bulbous
    /// </summary>
    XBV,

    /// <summary>
    /// Box, for liquids
    /// </summary>
    XBW,

    /// <summary>
    /// Board, in bundle/bunch/truss
    /// </summary>
    XBY,

    /// <summary>
    /// Bars, in bundle/bunch/truss
    /// </summary>
    XBZ,

    /// <summary>
    /// Crate, beer
    /// </summary>
    XCB,

    /// <summary>
    /// Churn
    /// </summary>
    XCC,

    /// <summary>
    /// Can, with handle and spout
    /// </summary>
    XCD,

    /// <summary>
    /// Creel
    /// </summary>
    XCE,

    /// <summary>
    /// Coffer
    /// </summary>
    XCF,

    /// <summary>
    /// Cage
    /// </summary>
    XCG,

    /// <summary>
    /// Coffin
    /// </summary>
    XCJ,

    /// <summary>
    /// Card
    /// </summary>
    XCM,

    /// <summary>
    /// Carboy, non-protected
    /// </summary>
    XCO,

    /// <summary>
    /// Carboy, protected
    /// </summary>
    XCP,

    /// <summary>
    /// Cover
    /// </summary>
    XCV,

    /// <summary>
    /// Canvas
    /// </summary>
    XCZ,

    /// <summary>
    /// Crate, multiple layer, plastic
    /// </summary>
    XDA,

    /// <summary>
    /// Crate, multiple layer, wooden
    /// </summary>
    XDB,

    /// <summary>
    /// Cage, Commonwealth Handling Equipment Pool (CHEP)
    /// </summary>
    XDG,

    /// <summary>
    /// Box, Commonwealth Handling Equipment Pool (CHEP), Eurobox
    /// </summary>
    XDH,

    /// <summary>
    /// Drum, iron
    /// </summary>
    XDI,

    /// <summary>
    /// Demijohn, non-protected
    /// </summary>
    XDJ,

    /// <summary>
    /// Crate, bulk, cardboard
    /// </summary>
    XDK,

    /// <summary>
    /// Crate, bulk, plastic
    /// </summary>
    XDL,

    /// <summary>
    /// Crate, bulk, wooden
    /// </summary>
    XDM,

    /// <summary>
    /// Dispenser
    /// </summary>
    XDN,

    /// <summary>
    /// Demijohn, protected
    /// </summary>
    XDP,

    /// <summary>
    /// Tray, one layer no cover, plastic
    /// </summary>
    XDS,

    /// <summary>
    /// Tray, one layer no cover, wooden
    /// </summary>
    XDT,

    /// <summary>
    /// Tray, one layer no cover, polystyrene
    /// </summary>
    XDU,

    /// <summary>
    /// Tray, one layer no cover, cardboard
    /// </summary>
    XDV,

    /// <summary>
    /// Tray, two layers no cover, plastic tray
    /// </summary>
    XDW,

    /// <summary>
    /// Tray, two layers no cover, wooden
    /// </summary>
    XDX,

    /// <summary>
    /// Tray, two layers no cover, cardboard
    /// </summary>
    XDY,

    /// <summary>
    /// Bag, plastic
    /// </summary>
    XEC,

    /// <summary>
    /// Case, with pallet base
    /// </summary>
    XED,

    /// <summary>
    /// Case, with pallet base, wooden
    /// </summary>
    XEE,

    /// <summary>
    /// Case, with pallet base, cardboard
    /// </summary>
    XEF,

    /// <summary>
    /// Case, with pallet base, plastic
    /// </summary>
    XEG,

    /// <summary>
    /// Case, with pallet base, metal
    /// </summary>
    XEH,

    /// <summary>
    /// Case, isothermic
    /// </summary>
    XEI,

    /// <summary>
    /// Flexibag
    /// </summary>
    XFB,

    /// <summary>
    /// Crate, fruit
    /// </summary>
    XFC,

    /// <summary>
    /// Crate, framed
    /// </summary>
    XFD,

    /// <summary>
    /// Flexitank
    /// </summary>
    XFE,

    /// <summary>
    /// Firkin
    /// </summary>
    XFI,

    /// <summary>
    /// Footlocker
    /// </summary>
    XFO,

    /// <summary>
    /// Filmpack
    /// </summary>
    XFP,

    /// <summary>
    /// Frame
    /// </summary>
    XFR,

    /// <summary>
    /// Foodtainer
    /// </summary>
    XFT,

    /// <summary>
    /// Cart, flatbed
    /// </summary>
    XFW,

    /// <summary>
    /// Bag, flexible container
    /// </summary>
    XFX,

    /// <summary>
    /// Bottle, gas
    /// </summary>
    XGB,

    /// <summary>
    /// Girder
    /// </summary>
    XGI,

    /// <summary>
    /// Container, gallon
    /// </summary>
    XGL,

    /// <summary>
    /// Tray, containing horizontally stacked flat items
    /// </summary>
    XGU,

    /// <summary>
    /// Bag, gunny
    /// </summary>
    XGY,

    /// <summary>
    /// Girders, in bundle/bunch/truss
    /// </summary>
    XGZ,

    /// <summary>
    /// Basket, with handle, plastic
    /// </summary>
    XHA,

    /// <summary>
    /// Basket, with handle, wooden
    /// </summary>
    XHB,

    /// <summary>
    /// Basket, with handle, cardboard
    /// </summary>
    XHC,

    /// <summary>
    /// Hogshead
    /// </summary>
    XHG,

    /// <summary>
    /// Hanger
    /// </summary>
    XHN,

    /// <summary>
    /// Hamper
    /// </summary>
    XHR,

    /// <summary>
    /// Package, display, wooden
    /// </summary>
    XIA,

    /// <summary>
    /// Package, display, cardboard
    /// </summary>
    XIB,

    /// <summary>
    /// Package, display, plastic
    /// </summary>
    XIC,

    /// <summary>
    /// Package, display, metal
    /// </summary>
    XID,

    /// <summary>
    /// Package, show
    /// </summary>
    XIE,

    /// <summary>
    /// Package, flow
    /// </summary>
    XIF,

    /// <summary>
    /// Package, paper wrapped
    /// </summary>
    XIG,

    /// <summary>
    /// Drum, plastic
    /// </summary>
    XIH,

    /// <summary>
    /// Package, cardboard, with bottle grip-holes
    /// </summary>
    XIK,

    /// <summary>
    /// Tray, rigid, lidded stackable (CEN TS 14482:2002)
    /// </summary>
    XIL,

    /// <summary>
    /// Ingot
    /// </summary>
    XIN,

    /// <summary>
    /// Ingots, in bundle/bunch/truss
    /// </summary>
    XIZ,

    /// <summary>
    /// Bag, jumbo
    /// </summary>
    XJB,

    /// <summary>
    /// Jerrican, rectangular
    /// </summary>
    XJC,

    /// <summary>
    /// Jug
    /// </summary>
    XJG,

    /// <summary>
    /// Jutebag
    /// </summary>
    XJT,

    /// <summary>
    /// Jerrican, cylindrical
    /// </summary>
    XJY,

    /// <summary>
    /// Kit
    /// </summary>
    XKI,

    /// <summary>
    /// Luggage
    /// </summary>
    XLE,

    /// <summary>
    /// Log
    /// </summary>
    XLG,

    /// <summary>
    /// Lot
    /// </summary>
    XLT,

    /// <summary>
    /// Lug
    /// </summary>
    XLU,

    /// <summary>
    /// Liftvan
    /// </summary>
    XLV,

    /// <summary>
    /// Logs, in bundle/bunch/truss
    /// </summary>
    XLZ,

    /// <summary>
    /// Crate, metal
    /// </summary>
    XMA,

    /// <summary>
    /// Bag, multiply
    /// </summary>
    XMB,

    /// <summary>
    /// Crate, milk
    /// </summary>
    XMC,

    /// <summary>
    /// Container, metal
    /// </summary>
    XME,

    /// <summary>
    /// Receptacle, metal
    /// </summary>
    XMR,

    /// <summary>
    /// Receptacle, plastic wrapped
    /// </summary>
    XMW,

    /// <summary>
    /// Matchbox
    /// </summary>
    XMX,

    /// <summary>
    /// Not available
    /// </summary>
    XNA,

    /// <summary>
    /// Unpacked or unpackaged, single unit
    /// </summary>
    XNF,

    /// <summary>
    /// Unpacked or unpackaged, multiple units
    /// </summary>
    XNG,

    /// <summary>
    /// Nest
    /// </summary>
    XNS,

    /// <summary>
    /// Net
    /// </summary>
    XNT,

    /// <summary>
    /// Net, tube, plastic
    /// </summary>
    XNU,

    /// <summary>
    /// Net, tube, textile
    /// </summary>
    XNV,

    /// <summary>
    /// Two sided cage on wheels with fixing strap
    /// </summary>
    XO1,

    /// <summary>
    /// Trolley
    /// </summary>
    XO2,

    /// <summary>
    /// Oneway pallet ISO 0 - 1/2 EURO Pallet
    /// </summary>
    XO3,

    /// <summary>
    /// Oneway pallet ISO 1 - 1/1 EURO Pallet
    /// </summary>
    XO4,

    /// <summary>
    /// Oneway pallet ISO 2 - 2/1 EURO Pallet
    /// </summary>
    XO5,

    /// <summary>
    /// Pallet with exceptional dimensions
    /// </summary>
    XO6,

    /// <summary>
    /// Wooden pallet  40 cm x 80 cm
    /// </summary>
    XO7,

    /// <summary>
    /// Plastic pallet SRS 60 cm x 80 cm
    /// </summary>
    XO8,

    /// <summary>
    /// Plastic pallet SRS 80 cm x 120 cm
    /// </summary>
    XO9,

    /// <summary>
    /// Pallet, CHEP 40 cm x 60 cm
    /// </summary>
    XOA,

    /// <summary>
    /// Pallet, CHEP 80 cm x 120 cm
    /// </summary>
    XOB,

    /// <summary>
    /// Pallet, CHEP 100 cm x 120 cm
    /// </summary>
    XOC,

    /// <summary>
    /// Pallet, AS 4068-1993
    /// </summary>
    XOD,

    /// <summary>
    /// Pallet, ISO T11
    /// </summary>
    XOE,

    /// <summary>
    /// Platform, unspecified weight or dimension
    /// </summary>
    XOF,

    /// <summary>
    /// Pallet ISO 0 - 1/2 EURO Pallet
    /// </summary>
    XOG,

    /// <summary>
    /// Pallet ISO 1 - 1/1 EURO Pallet
    /// </summary>
    XOH,

    /// <summary>
    /// Pallet ISO 2 – 2/1 EURO Pallet
    /// </summary>
    XOI,

    /// <summary>
    /// 1/4 EURO Pallet
    /// </summary>
    XOJ,

    /// <summary>
    /// 1/8 EURO Pallet
    /// </summary>
    XOL,

    /// <summary>
    /// Synthetic pallet ISO 1
    /// </summary>
    XOM,

    /// <summary>
    /// Synthetic pallet ISO 2
    /// </summary>
    XON,

    /// <summary>
    /// Wholesaler pallet
    /// </summary>
    XOP,

    /// <summary>
    /// Pallet 80 X 100 cm
    /// </summary>
    XOQ,

    /// <summary>
    /// Pallet 60 X 100 cm
    /// </summary>
    XOR,

    /// <summary>
    /// Oneway pallet
    /// </summary>
    XOS,

    /// <summary>
    /// Returnable pallet
    /// </summary>
    XOV,

    /// <summary>
    /// Large bag, pallet sized
    /// </summary>
    XOW,

    /// <summary>
    /// Octabin
    /// </summary>
    XOT,

    /// <summary>
    /// A wheeled pallet with raised rim (81 x 67 x 135)
    /// </summary>
    XOX,

    /// <summary>
    /// A Wheeled pallet with raised rim (81 x 72 x 135)
    /// </summary>
    XOY,

    /// <summary>
    /// Wheeled pallet with raised rim ( 81 x 60 x 16)
    /// </summary>
    XOZ,

    /// <summary>
    /// CHEP pallet 60 cm x 80 cm
    /// </summary>
    XP1,

    /// <summary>
    /// Pan
    /// </summary>
    XP2,

    /// <summary>
    /// LPR pallet 60 cm x 80 cm
    /// </summary>
    XP3,

    /// <summary>
    /// LPR pallet 80 cm x 120 cm
    /// </summary>
    XP4,

    /// <summary>
    /// Pallet, box Combined open-ended box and pallet
    /// </summary>
    XPB,

    /// <summary>
    /// Parcel
    /// </summary>
    XPC,

    /// <summary>
    /// Pallet, modular, collars 80cms * 100cms
    /// </summary>
    XPD,

    /// <summary>
    /// Pallet, modular, collars 80cms * 120cms
    /// </summary>
    XPE,

    /// <summary>
    /// Pen
    /// </summary>
    XPF,

    /// <summary>
    /// Plate
    /// </summary>
    XPG,

    /// <summary>
    /// Pitcher
    /// </summary>
    XPH,

    /// <summary>
    /// Pipe
    /// </summary>
    XPI,

    /// <summary>
    /// Punnet
    /// </summary>
    XPJ,

    /// <summary>
    /// Plank
    /// </summary>
    XPN,

    /// <summary>
    /// Receptacle, plastic
    /// </summary>
    XPR,

    /// <summary>
    /// Pipes, in bundle/bunch/truss
    /// </summary>
    XPV,

    /// <summary>
    /// Plates, in bundle/bunch/truss
    /// </summary>
    XPY,

    /// <summary>
    /// Planks, in bundle/bunch/truss
    /// </summary>
    XPZ,

    /// <summary>
    /// Drum, steel, non-removable head
    /// </summary>
    XQA,

    /// <summary>
    /// Drum, steel, removable head
    /// </summary>
    XQB,

    /// <summary>
    /// Drum, aluminium, non-removable head
    /// </summary>
    XQC,

    /// <summary>
    /// Drum, aluminium, removable head
    /// </summary>
    XQD,

    /// <summary>
    /// Drum, plastic, non-removable head
    /// </summary>
    XQF,

    /// <summary>
    /// Drum, plastic, removable head
    /// </summary>
    XQG,

    /// <summary>
    /// Barrel, wooden, bung type
    /// </summary>
    XQH,

    /// <summary>
    /// Barrel, wooden, removable head
    /// </summary>
    XQJ,

    /// <summary>
    /// Jerrican, steel, non-removable head
    /// </summary>
    XQK,

    /// <summary>
    /// Jerrican, steel, removable head
    /// </summary>
    XQL,

    /// <summary>
    /// Jerrican, plastic, non-removable head
    /// </summary>
    XQM,

    /// <summary>
    /// Jerrican, plastic, removable head
    /// </summary>
    XQN,

    /// <summary>
    /// Box, wooden, natural wood, ordinary
    /// </summary>
    XQP,

    /// <summary>
    /// Box, wooden, natural wood, with sift proof walls
    /// </summary>
    XQQ,

    /// <summary>
    /// Box, plastic, expanded
    /// </summary>
    XQR,

    /// <summary>
    /// Box, plastic, solid
    /// </summary>
    XQS,

    /// <summary>
    /// Ring
    /// </summary>
    XRG,

    /// <summary>
    /// Rack, clothing hanger
    /// </summary>
    XRJ,

    /// <summary>
    /// Rack
    /// </summary>
    XRK,

    /// <summary>
    /// Rednet
    /// </summary>
    XRT,

    /// <summary>
    /// Rods, in bundle/bunch/truss
    /// </summary>
    XRZ,

    /// <summary>
    /// Slab
    /// </summary>
    XSB,

    /// <summary>
    /// Crate, shallow
    /// </summary>
    XSC,

    /// <summary>
    /// Spindle
    /// </summary>
    XSD,

    /// <summary>
    /// Sea-chest
    /// </summary>
    XSE,

    /// <summary>
    /// Skid
    /// </summary>
    XSI,

    /// <summary>
    /// Case, skeleton
    /// </summary>
    XSK,

    /// <summary>
    /// Slipsheet
    /// </summary>
    XSL,

    /// <summary>
    /// Sheetmetal
    /// </summary>
    XSM,

    /// <summary>
    /// Sheet, plastic wrapping
    /// </summary>
    XSP,

    /// <summary>
    /// Case, steel
    /// </summary>
    XSS,

    /// <summary>
    /// Suitcase
    /// </summary>
    XSU,

    /// <summary>
    /// Envelope, steel
    /// </summary>
    XSV,

    /// <summary>
    /// Shrinkwrapped
    /// </summary>
    XSW,

    /// <summary>
    /// Set
    /// </summary>
    XSX,

    /// <summary>
    /// Sleeve
    /// </summary>
    XSY,

    /// <summary>
    /// Sheets, in bundle/bunch/truss
    /// </summary>
    XSZ,

    /// <summary>
    /// Tablet
    /// </summary>
    XT1,

    /// <summary>
    /// Tub
    /// </summary>
    XTB,

    /// <summary>
    /// Tea-chest
    /// </summary>
    XTC,

    /// <summary>
    /// Tube, collapsible
    /// </summary>
    XTD,

    /// <summary>
    /// Tyre
    /// </summary>
    XTE,

    /// <summary>
    /// Tank container, generic
    /// </summary>
    XTG,

    /// <summary>
    /// Tierce
    /// </summary>
    XTI,

    /// <summary>
    /// Tank, rectangular
    /// </summary>
    XTK,

    /// <summary>
    /// Tub, with lid
    /// </summary>
    XTL,

    /// <summary>
    /// Tun
    /// </summary>
    XTO,

    /// <summary>
    /// Trunk
    /// </summary>
    XTR,

    /// <summary>
    /// Truss
    /// </summary>
    XTS,

    /// <summary>
    /// Bag, tote
    /// </summary>
    XTT,

    /// <summary>
    /// Tube, with nozzle
    /// </summary>
    XTV,

    /// <summary>
    /// Pallet, triwall
    /// </summary>
    XTW,

    /// <summary>
    /// Tank, cylindrical
    /// </summary>
    XTY,

    /// <summary>
    /// Tubes, in bundle/bunch/truss
    /// </summary>
    XTZ,

    /// <summary>
    /// Uncaged
    /// </summary>
    XUC,

    /// <summary>
    /// Bulk, gas (at 1031 mbar and 15°C)
    /// </summary>
    XVG,

    /// <summary>
    /// Vanpack
    /// </summary>
    XVK,

    /// <summary>
    /// Bulk, liquid
    /// </summary>
    XVL,

    /// <summary>
    /// Bulk, solid, large particles (“nodules”)
    /// </summary>
    XVO,

    /// <summary>
    /// Vacuum-packed
    /// </summary>
    XVP,

    /// <summary>
    /// Bulk, liquefied gas (at abnormal temperature/pressure)
    /// </summary>
    XVQ,

    /// <summary>
    /// Vehicle
    /// </summary>
    XVN,

    /// <summary>
    /// Bulk, solid, granular particles (“grains”)
    /// </summary>
    XVR,

    /// <summary>
    /// Bulk, scrap metal
    /// </summary>
    XVS,

    /// <summary>
    /// Bulk, solid, fine particles (“powders”)
    /// </summary>
    XVY,

    /// <summary>
    /// Intermediate bulk container
    /// </summary>
    XWA,

    /// <summary>
    /// Wickerbottle
    /// </summary>
    XWB,

    /// <summary>
    /// Intermediate bulk container, steel
    /// </summary>
    XWC,

    /// <summary>
    /// Intermediate bulk container, aluminium
    /// </summary>
    XWD,

    /// <summary>
    /// Intermediate bulk container, metal
    /// </summary>
    XWF,

    /// <summary>
    /// Intermediate bulk container, steel, pressurised &amp;gt; 10 kpa
    /// </summary>
    XWG,

    /// <summary>
    /// Intermediate bulk container, aluminium, pressurised &amp;gt; 10 kpa
    /// </summary>
    XWH,

    /// <summary>
    /// Intermediate bulk container, metal, pressure 10 kpa
    /// </summary>
    XWJ,

    /// <summary>
    /// Intermediate bulk container, steel, liquid
    /// </summary>
    XWK,

    /// <summary>
    /// Intermediate bulk container, aluminium, liquid
    /// </summary>
    XWL,

    /// <summary>
    /// Intermediate bulk container, metal, liquid
    /// </summary>
    XWM,

    /// <summary>
    /// Intermediate bulk container, woven plastic, without coat/liner
    /// </summary>
    XWN,

    /// <summary>
    /// Intermediate bulk container, woven plastic, coated
    /// </summary>
    XWP,

    /// <summary>
    /// Intermediate bulk container, woven plastic, with liner
    /// </summary>
    XWQ,

    /// <summary>
    /// Intermediate bulk container, woven plastic, coated and liner
    /// </summary>
    XWR,

    /// <summary>
    /// Intermediate bulk container, plastic film
    /// </summary>
    XWS,

    /// <summary>
    /// Intermediate bulk container, textile with out coat/liner
    /// </summary>
    XWT,

    /// <summary>
    /// Intermediate bulk container, natural wood, with inner liner
    /// </summary>
    XWU,

    /// <summary>
    /// Intermediate bulk container, textile, coated
    /// </summary>
    XWV,

    /// <summary>
    /// Intermediate bulk container, textile, with liner
    /// </summary>
    XWW,

    /// <summary>
    /// Intermediate bulk container, textile, coated and liner
    /// </summary>
    XWX,

    /// <summary>
    /// Intermediate bulk container, plywood, with inner liner
    /// </summary>
    XWY,

    /// <summary>
    /// Intermediate bulk container, reconstituted wood, with inner liner
    /// </summary>
    XWZ,

    /// <summary>
    /// Bag, woven plastic, without inner coat/liner
    /// </summary>
    XXA,

    /// <summary>
    /// Bag, woven plastic, sift proof
    /// </summary>
    XXB,

    /// <summary>
    /// Bag, woven plastic, water resistant
    /// </summary>
    XXC,

    /// <summary>
    /// Bag, textile, without inner coat/liner
    /// </summary>
    XXF,

    /// <summary>
    /// Bag, textile, sift proof
    /// </summary>
    XXG,

    /// <summary>
    /// Bag, textile, water resistant
    /// </summary>
    XXH,

    /// <summary>
    /// Bag, paper, multi-wall
    /// </summary>
    XXJ,

    /// <summary>
    /// Bag, paper, multi-wall, water resistant
    /// </summary>
    XXK,

    /// <summary>
    /// Composite packaging, plastic receptacle in steel drum
    /// </summary>
    XYA,

    /// <summary>
    /// Composite packaging, plastic receptacle in steel crate box
    /// </summary>
    XYB,

    /// <summary>
    /// Composite packaging, plastic receptacle in aluminium drum
    /// </summary>
    XYC,

    /// <summary>
    /// Composite packaging, plastic receptacle in aluminium crate
    /// </summary>
    XYD,

    /// <summary>
    /// Composite packaging, plastic receptacle in wooden box
    /// </summary>
    XYF,

    /// <summary>
    /// Composite packaging, plastic receptacle in plywood drum
    /// </summary>
    XYG,

    /// <summary>
    /// Composite packaging, plastic receptacle in plywood box
    /// </summary>
    XYH,

    /// <summary>
    /// Composite packaging, plastic receptacle in fibre drum
    /// </summary>
    XYJ,

    /// <summary>
    /// Composite packaging, plastic receptacle in fibreboard box
    /// </summary>
    XYK,

    /// <summary>
    /// Composite packaging, plastic receptacle in plastic drum
    /// </summary>
    XYL,

    /// <summary>
    /// Composite packaging, plastic receptacle in solid plastic box
    /// </summary>
    XYM,

    /// <summary>
    /// Composite packaging, glass receptacle in steel drum
    /// </summary>
    XYN,

    /// <summary>
    /// Composite packaging, glass receptacle in steel crate box
    /// </summary>
    XYP,

    /// <summary>
    /// Composite packaging, glass receptacle in aluminium drum
    /// </summary>
    XYQ,

    /// <summary>
    /// Composite packaging, glass receptacle in aluminium crate
    /// </summary>
    XYR,

    /// <summary>
    /// Composite packaging, glass receptacle in wooden box
    /// </summary>
    XYS,

    /// <summary>
    /// Composite packaging, glass receptacle in plywood drum
    /// </summary>
    XYT,

    /// <summary>
    /// Composite packaging, glass receptacle in wickerwork hamper
    /// </summary>
    XYV,

    /// <summary>
    /// Composite packaging, glass receptacle in fibre drum
    /// </summary>
    XYW,

    /// <summary>
    /// Composite packaging, glass receptacle in fibreboard box
    /// </summary>
    XYX,

    /// <summary>
    /// Composite packaging, glass receptacle in expandable plastic pack
    /// </summary>
    XYY,

    /// <summary>
    /// Composite packaging, glass receptacle in solid plastic pack
    /// </summary>
    XYZ,

    /// <summary>
    /// Intermediate bulk container, paper, multi-wall
    /// </summary>
    XZA,

    /// <summary>
    /// Bag, large
    /// </summary>
    XZB,

    /// <summary>
    /// Intermediate bulk container, paper, multi-wall, water resistant
    /// </summary>
    XZC,

    /// <summary>
    /// Intermediate bulk container, rigid plastic, with structural equipment, solids
    /// </summary>
    XZD,

    /// <summary>
    /// Intermediate bulk container, rigid plastic, freestanding, solids
    /// </summary>
    XZF,

    /// <summary>
    /// Intermediate bulk container, rigid plastic, with structural equipment, pressurised
    /// </summary>
    XZG,

    /// <summary>
    /// Intermediate bulk container, rigid plastic, freestanding, pressurised
    /// </summary>
    XZH,

    /// <summary>
    /// Intermediate bulk container, rigid plastic, with structural equipment, liquids
    /// </summary>
    XZJ,

    /// <summary>
    /// Intermediate bulk container, rigid plastic, freestanding, liquids
    /// </summary>
    XZK,

    /// <summary>
    /// Intermediate bulk container, composite, rigid plastic, solids
    /// </summary>
    XZL,

    /// <summary>
    /// Intermediate bulk container, composite, flexible plastic, solids
    /// </summary>
    XZM,

    /// <summary>
    /// Intermediate bulk container, composite, rigid plastic, pressurised
    /// </summary>
    XZN,

    /// <summary>
    /// Intermediate bulk container, composite, flexible plastic, pressurised
    /// </summary>
    XZP,

    /// <summary>
    /// Intermediate bulk container, composite, rigid plastic, liquids
    /// </summary>
    XZQ,

    /// <summary>
    /// Intermediate bulk container, composite, flexible plastic, liquids
    /// </summary>
    XZR,

    /// <summary>
    /// Intermediate bulk container, composite
    /// </summary>
    XZS,

    /// <summary>
    /// Intermediate bulk container, fibreboard
    /// </summary>
    XZT,

    /// <summary>
    /// Intermediate bulk container, flexible
    /// </summary>
    XZU,

    /// <summary>
    /// Intermediate bulk container, metal, other than steel
    /// </summary>
    XZV,

    /// <summary>
    /// Intermediate bulk container, natural wood
    /// </summary>
    XZW,

    /// <summary>
    /// Intermediate bulk container, plywood
    /// </summary>
    XZX,

    /// <summary>
    /// Intermediate bulk container, reconstituted wood
    /// </summary>
    XZY,

    /// <summary>
    /// Mutually defined
    /// </summary>
    XZZ
}
