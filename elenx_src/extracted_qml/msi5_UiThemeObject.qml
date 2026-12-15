/*
 * Copyright (C) 2020-2021 BlueStack Systems, Inc.
 * All Rights Reserved
 *
 * THIS IS UNPUBLISHED PROPRIETARY SOURCE CODE OF BLUESTACK SYSTEMS, INC.
 * The copyright notice above does not evidence any actual or intended
 * publication of such source code.
 */
import QtQuick 2.15

QtObject {
    property string pProductLocale: "en-US"
    property string pFontFamily: pProductLocale === "zh-TW" ? "Microsoft JhengHei" : "Segoe UI"

    property QtObject colors: QtObject {
        property color primary100: "#0B0C0E"
        property color primary90: "#17181C"
        property color primary80: "#21242C"
        property color primary70: "#000000"
        property color primary60: "#454954"
        property color primary50: "#5C6170"
        property color primary40: "#8F94A3"
        property color primary30: "#ABAFBA"
        property color primary20: "#C7C9D1"
        property color primary10: "#FFFFFF"

        property color subWindowHeader: primary70
        property color subWindowHeaderClick: "#EB2C43"
        property color subWindowBg: primary80
        property color seperator: "#2E3038"

        property color accentNormal: "#EB2C43"
        property color accentHover: "#FF333B"
        property color accentClick: "#C61017"
        property color accentClickTransparent: "#4DC61017"

        property color secondaryNormal: "#F0F1F4"
        property color secondaryHover: "#FFFFFF"
        property color secondaryClick: "#E3E4E8"

        property color tertiaryNormal: primary50
        property color tertiaryHover: primary40
        property color tertiaryClick: primary60

        property color dangerNormal: "#ED1C24"
        property color dangerHover: "#FF333B"
        property color dangerClick: "#C61017"
        property color dangerDark: "#3D2029"
        property color dangerTranslucent: "#CCD7412A"
        property color dangerTransparent: "#33EB553E"

        property color alternateNormal: "#7AC143"
        property color alternateHover: "#89D94C"
        property color alternateClick: "#67BD24"

        property color notice: "#AA00FF"
        property color success: "#78D62F"
        property color warning: "#EB2C43"
        property color error: "#EB5D3E"

        property color overlayPrimary: "#9923252B"
        property color overLayBlack: "#CC000000"
        property color overLayGray: "#99000000"
        property color overLayBright: "#99FFFFFF"
        property color overLayTint: "#555E6B"

        property color black: "#000000"
        property color transparent: "#00000000"
        property color white: "#FFFFFF"

        property color cloudGradientPrimary: "#334569"
        property color cloudGradientSecondary: "#6C486A"

        property color notificationGradientPrimary: "#DC602A"
        property color notificationGradientSecondary: "#F24D5A"
    }

    property QtObject gradients: QtObject {
        property Gradient gradientButton: Gradient {
            orientation: Gradient.Horizontal
            GradientStop { position: 0.0; color: "#EB2C43" }
            GradientStop { position: 1.0; color: "#3441E2" }
        }
    }

    property QtObject fonts: QtObject {
        property font titleLargest: Qt.font({
                                                   "family": pFontFamily,
                                                   "styleName": "Medium",
						   "weight": Font.Medium,
                                                   "pixelSize": 36
                                               })
        property font titleExtraLarge: Qt.font({
                                                   "family": pFontFamily,
                                                   "styleName": "Medium",
						   "weight": Font.Medium,
                                                   "pixelSize": 24
                                               })
        property font titleLarge: Qt.font({
                                              "family": pFontFamily,
                                              "styleName": "Medium",
					      "weight": Font.Medium,
                                              "pixelSize": 18
                                          })
        property font titleMedium: Qt.font({
                                               "family": pFontFamily,
                                               "styleName": "Medium",
					       "weight": Font.Medium,
                                               "pixelSize": 16
                                           })
        property font titleSmall: Qt.font({
                                              "family": pFontFamily,
                                              "styleName": "Medium",
					      "weight": Font.Medium,
                                              "pixelSize": 14
                                          })
        property font titleExtraSmall: Qt.font({
                                                   "family": pFontFamily,
                                                   "styleName": "Medium",
						   "weight": Font.Medium,
                                                   "pixelSize": 13
                                               })
        property font titleSmallest: Qt.font({
                                                 "family": pFontFamily,
                                                 "styleName": "Medium",
						 "weight": Font.Medium,
                                                 "pixelSize": 12
                                             })
        property font bodyLargest: Qt.font({
                                                  "family": pFontFamily,
                                                  "styleName": "Regular",
						  "weight": Font.Normal,
                                                  "pixelSize": 18
                                              })
        property font bodyExtraLarge: Qt.font({
                                                  "family": pFontFamily,
                                                  "styleName": "Regular",
						  "weight": Font.Normal,
                                                  "pixelSize": 16
                                              })
        property font bodyLarge: Qt.font({
                                             "family": pFontFamily,
                                             "styleName": "Regular",
					     "weight": Font.Normal,
                                             "pixelSize": 14
                                         })
        property font bodyMedium: Qt.font({
                                              "family": pFontFamily,
                                              "styleName": "Regular",
					      "weight": Font.Normal,
                                              "pixelSize": 13
                                          })
        property font bodySmall: Qt.font({
                                             "family": pFontFamily,
                                             "styleName": "Regular",
                                             "weight": Font.Normal,
                                             "pixelSize": 12
                                         })
        property font bodyExtraSmall: Qt.font({
                                                  "family": pFontFamily,
                                                  "styleName": "Regular",
                                                  "weight": Font.Normal,
                                                  "pixelSize": 11
                                              })
        property font bodySmallest: Qt.font({
                                                "family": pFontFamily,
                                                "styleName": "Regular",
                                                "weight": Font.Normal,
                                                "pixelSize": 10
                                            })
        property font bodyTiny: Qt.font({
                                                "family": pFontFamily,
                                                "styleName": "Regular",
                                                "weight": Font.Normal,
                                                "pixelSize": 9
                                            })
        property font overline: Qt.font({
                                            "family": pFontFamily,
                                            "styleName": "Regular",
                                            "weight": Font.Normal,
                                            "pixelSize": 10,
                                            "capitalization": Font.AllUppercase,
                                            "letterSpacing": 0.1
                                        })
        property font buttonExtraLarge: Qt.font({
                                                "family": pFontFamily,
                                                "styleName": "Medium",
                                                "weight": Font.Medium,
                                                "pixelSize": 22
                                            })
        property font buttonLarge: Qt.font({
                                               "family": pFontFamily,
                                               "styleName": "Medium",
                                               "weight": Font.Medium,
                                               "pixelSize": 20
                                           })
        property font buttonMedium: Qt.font({
                                                "family": pFontFamily,
                                                "styleName": "Medium",
                                                "weight": Font.Medium,
                                                "pixelSize": 15
                                            })
        property font buttonSmall: Qt.font({
                                               "family": pFontFamily,
                                               "styleName": "Medium",
                                               "weight": Font.Medium,
                                               "pixelSize": 11
                                           })
        property font overlineSmall: Qt.font({
                                                    "family": pFontFamily,
                                                    "styleName": "Regular",
                                                    "weight": Font.Normal,
                                                    "pixelSize": 8,
                                                    "capitalization": Font.AllUppercase,
                                                    "letterSpacing": 0.1
                                                })
       
    }

    property QtObject buttons: QtObject {
        property QtObject sizes: QtObject {
            property QtObject extraLargeCompound: QtObject {
                property real height: 52
                property real radius: 0
                property real horizontalPadding: 16
                property real spacing: 2
                property font textFont: fonts.buttonMedium
                property font subTextFont: fonts.bodyExtraSmall
                property real iconWidth: 16
                property real iconHeight: 16
            }
            property QtObject extraLarge: QtObject {
                property real height: 48
                property real radius: 0
                property real horizontalPadding: 20
                property real spacing: 12
                property font textFont: fonts.buttonLarge
                property font subTextFont: fonts.bodyExtraSmall
                property real iconWidth: 20
                property real iconHeight: 20
            }
            property QtObject large: QtObject {
                property real height: 48
                property real radius: 0
                property real horizontalPadding: 20
                property real spacing: 12
                property font textFont: fonts.buttonLarge
                property font subTextFont: fonts.bodyExtraSmall
                property real iconWidth: 20
                property real iconHeight: 20
            }

            property QtObject medium: QtObject {
                property real height: 32
                property real radius: 0
                property real horizontalPadding: 16
                property real spacing: 8
                property font textFont: fonts.buttonMedium
                property font subTextFont: fonts.bodyExtraSmall
                property real iconWidth: 16
                property real iconHeight: 16
            }

            property QtObject small: QtObject {
                property real height: 23
                property real radius: 0
                property real horizontalPadding: 10
                property real spacing: 6
                property font textFont: fonts.buttonSmall
                property font subTextFont: fonts.bodyExtraSmall
                property real iconWidth: 12
                property real iconHeight: 12
            }
        }

        property QtObject colors: QtObject {
            property QtObject accent: QtObject {
                property QtObject normal: QtObject {
                    property color background: "#21242C"
                    property color textColor: colors.primary10
                    property color subTextColor: colors.primary10
                    property color borderColor: "#21242C"
                    property Gradient borderGradient: gradients.gradientButton
                }
                property QtObject hover: QtObject {
                    property color background: "#131621"
                    property color textColor: colors.primary10
                    property color subTextColor: colors.primary10
                    property color borderColor: "#131621"
                    property Gradient borderGradient: gradients.gradientButton
                }
                property QtObject click: QtObject {
                    property color background: "#21242C"
                    property color textColor: colors.primary10
                    property color subTextColor: colors.primary10
                    property color borderColor: "#21242C"
                    property Gradient borderGradient: gradients.gradientButton
                }
            }

            property QtObject secondary: QtObject {
                property QtObject normal: QtObject {
                    property color background: "#21242C"
                    property color textColor: "#ffffff"
                    property color subTextColor: "#ffffff"
                    property color borderColor: "#555E6B"
                    property Gradient borderGradient: null
                }
                property QtObject hover: QtObject {
                    property color background: "#131621"
                    property color textColor: "#ffffff"
                    property color subTextColor: "#ffffff"
                    property color borderColor: "#555E6B"
                    property Gradient borderGradient: null
                }
                property QtObject click: QtObject {
                    property color background: "#21242C"
                    property color textColor: "#EB2C43"
                    property color subTextColor: "#EB2C43"
                    property color borderColor: "#555E6B"
                    property Gradient borderGradient: null
                }
            }

            property QtObject tertiary: QtObject {
                property QtObject normal: QtObject {
                    property color background: "#21242C"
                    property color textColor: colors.primary10
                    property color subTextColor: colors.primary10
                    property color borderColor: "#555E6B"
                    property Gradient borderGradient: null
                }
                property QtObject hover: QtObject {
                    property color background: "#131621"
                    property color textColor: colors.primary10
                    property color subTextColor: colors.primary10
                    property color borderColor: "#555E6B"
                    property Gradient borderGradient: null
                }
                property QtObject click: QtObject {
                    property color background: "#21242C"
                    property color textColor: colors.primary10
                    property color subTextColor: colors.primary10
                    property color borderColor: "#555E6B"
                    property Gradient borderGradient: null
                }
            }

            property QtObject cloudButton: QtObject {
                property QtObject normal: QtObject {
                    property color background: "#6F5A7C"
                    property color borderColor: "#6F5A7C"
                    property color textColor: colors.primary10
                    property color subTextColor: colors.primary10
                    property Gradient borderGradient: null
                }
                property QtObject hover: QtObject {
                    property color background: "#7F698D"
                    property color borderColor: "#7F698D"
                    property color textColor: colors.primary10
                    property color subTextColor: colors.primary10
                    property Gradient borderGradient: null
                }
                property QtObject click: QtObject {
                    property color background: "#6F5A7C";
                    property color borderColor: colors.transparent
                    property color textColor: colors.primary10
                    property color subTextColor: colors.primary10
                    property Gradient borderGradient: null
                }
            }

            property QtObject danger: QtObject {
                property QtObject normal: QtObject {
                    property color background: "#21242C"
                    property color textColor: colors.primary10
                    property color subTextColor: colors.primary10
                    property color borderColor: "#21242C"
                    property Gradient borderGradient: gradients.gradientButton
                }
                property QtObject hover: QtObject {
                    property color background: "#131621"
                    property color textColor: colors.primary10
                    property color subTextColor: colors.primary10
                    property color borderColor: "#131621"
                    property Gradient borderGradient: gradients.gradientButton
                }
                property QtObject click: QtObject {
                    property color background: "#21242C"
                    property color textColor: colors.primary10
                    property color subTextColor: colors.primary10
                    property color borderColor: "#21242C"
                    property Gradient borderGradient: gradients.gradientButton
                }
            }

            property QtObject transparent: QtObject {
                property QtObject normal: QtObject {
                    property color background: "#00000000"
                    property color textColor: colors.primary20
                    property color subTextColor: colors.primary20
                    property color borderColor: "#00000000"
                    property Gradient borderGradient: null
                }
                property QtObject hover: QtObject {
                    property color background: "#00000000"
                    property color textColor: colors.primary10
                    property color subTextColor: colors.primary10
                    property color borderColor: "#00000000"
                    property Gradient borderGradient: null
                }
                property QtObject click: QtObject {
                    property color background: "#00000000"
                    property color textColor: colors.primary20
                    property color subTextColor: colors.primary20
                    property color borderColor: "#00000000"
                    property Gradient borderGradient: null
                }
            }

            property QtObject outline: QtObject {
                property QtObject normal: QtObject {
                    property color background: "#21242C"
                    property color textColor: colors.primary10
                    property color subTextColor: colors.primary10
                    property color borderColor: "#21242C"
                    property Gradient borderGradient: gradients.gradientButton
                }
                property QtObject hover: QtObject {
                    property color background: "#131621"
                    property color textColor: colors.primary10
                    property color subTextColor: colors.primary10
                    property color borderColor: "#131621"
                    property Gradient borderGradient: gradients.gradientButton
                }
                property QtObject click: QtObject {
                    property color background: "#21242C"
                    property color textColor: colors.primary10
                    property color subTextColor: colors.primary10
                    property color borderColor: "#21242C"
                    property Gradient borderGradient: gradients.gradientButton
                }
            }

            property QtObject accentWhiteBorder: QtObject {
                property QtObject normal: QtObject {
                    property color background: colors.accentNormal
                    property color borderColor: colors.white
                    property color textColor: colors.primary10
                    property color subTextColor: colors.primary10
                    property Gradient borderGradient: null
                }
                property QtObject hover: QtObject {
                    property color background: colors.accentHover
                    property color borderColor: colors.white
                    property color textColor: colors.primary10
                    property color subTextColor: colors.primary10
                    property Gradient borderGradient: null
                }
                property QtObject click: QtObject {
                    property color background: colors.accentClick
                    property color borderColor: colors.white
                    property color textColor: colors.primary10
                    property color subTextColor: colors.primary10
                    property Gradient borderGradient: null
                }
            }

	    property QtObject alternate: QtObject {
                property QtObject normal: QtObject {
                    property color background: colors.alternateNormal
                    property color borderColor: colors.transparent
                    property color textColor: colors.primary10
                    property color subTextColor: colors.primary10
                    property Gradient borderGradient: null
                }
                property QtObject hover: QtObject {
                    property color background: colors.alternateHover
                    property color borderColor: colors.transparent
                    property color textColor: colors.primary10
                    property color subTextColor: colors.primary10
                    property Gradient borderGradient: null
                }
                property QtObject click: QtObject {
                    property color background: colors.alternateClick
                    property color borderColor: colors.transparent
                    property color textColor: colors.primary10
                    property color subTextColor: colors.primary10
                    property Gradient borderGradient: null
                }
            }
        }
    }

    property QtObject textFields: QtObject {
        property QtObject sizes: QtObject {
            property QtObject medium: QtObject {
                property real height: 32
                property real horizontalPadding: 8
                property font textFont: fonts.bodyLarge
            }

            property QtObject small: QtObject {
                property real height: 24
                property real horizontalPadding: 8
                property font textFont: fonts.bodySmall
            }

            property QtObject extraSmall: QtObject {
                property real height: 21
                property real horizontalPadding: 6
                property font textFont: fonts.bodyExtraSmall
            }
        }

        property QtObject colors: QtObject {
            property QtObject accent: QtObject {
                property QtObject normal: QtObject {
                    property color background: colors.primary90
                    property color textColor: colors.primary20
                    property color border: colors.primary50
                }
                property QtObject hover: QtObject {
                    property color background: colors.primary90
                    property color textColor: colors.primary20
                    property color border: colors.accentNormal
                }
                property QtObject active: QtObject {
                    property color background: colors.primary90
                    property color textColor: colors.primary10
                    property color border: colors.accentHover
                }
                property QtObject warning: QtObject {
                    property color background: colors.primary90
                    property color textColor: colors.primary10
                    property color border: colors.warning
                }
                property QtObject error: QtObject {
                    property color background: colors.primary90
                    property color textColor: colors.primary10
                    property color border: colors.dangerNormal
                }

                property color selection: colors.primary50
                property color selectionText: colors.primary10
            }
        }
    }

    property QtObject checkBoxes: QtObject {
        property QtObject sizes: QtObject {
            property QtObject medium: QtObject {
                property real iconWidth: 14
                property real iconHeight: 14
                property string iconAsset: "MediumCheckbox"
                property real spacing: 8
                property font textFont: fonts.bodyLarge
            }

            property QtObject small: QtObject {
                property real iconWidth: 12
                property real iconHeight: 12
                property string iconAsset: "SmallCheckbox"
                property real spacing: 8
                property font textFont: fonts.bodySmall
            }
        }
    }

    property QtObject radioButtons: QtObject {
        property QtObject sizes: QtObject {
            property QtObject medium: QtObject {
                property real iconWidth: 14
                property real iconHeight: 14
                property string iconAsset: "MediumRadio"
                property real spacing: 8
                property font textFont: fonts.bodyLarge
            }

            property QtObject small: QtObject {
                property real iconWidth: 12
                property real iconHeight: 12
                property string iconAsset: "SmallRadio"
                property real spacing: 8
                property font textFont: fonts.bodySmall
            }
        }
    }

    property QtObject comboBoxes: QtObject {
        property QtObject sizes: QtObject {
            property QtObject medium: QtObject {
                property real height: 32
                property real indicatorWidth: 32
                property real indicatorImageWidth: 16
                property real indicatorImageHeight: 16
                property real maxDropDownHeight: 160
                property string indicatorAsset: "DownArrow"
                property QtObject textField: textFields.sizes.medium
            }

            property QtObject small: QtObject {
                property real height: 24
                property real indicatorWidth: 24
                property real indicatorImageWidth: 16
                property real indicatorImageHeight: 16
                property real maxDropDownHeight: 120
                property string indicatorAsset: "DownArrow"
                property QtObject textField: textFields.sizes.small
            }

            property QtObject extraSmall: QtObject {
                property real height: 21
                property real indicatorWidth: 24
                property real indicatorImageWidth: 16
                property real indicatorImageHeight: 16
                property real maxDropDownHeight: 100
                property string indicatorAsset: "DownArrow"
                property QtObject textField: textFields.sizes.extraSmall
            }
        }

        property QtObject colors: QtObject {
            property QtObject accent: QtObject {
                property QtObject normal: QtObject {
                    property color background: colors.primary90
                    property color border: colors.primary50
                }
                property QtObject hover: QtObject {
                    property color background: colors.primary90
                    property color border: colors.accentNormal
                }
                property QtObject error: QtObject {
                    property color background: colors.primary90
                    property color border: colors.dangerNormal
                }

                property color dropDownSelection: colors.primary100
                property color dropDownHighlight: colors.primary60
                property QtObject textField: textFields.colors.accent
            }
        }
    }

    property QtObject sliders: QtObject {
        property QtObject sizes: QtObject {
            property QtObject medium: QtObject {
                property real handleWidth: 20
                property real handleHeight: 20
                property real sliderHeight: 2
                property font rangeValueFont: fonts.bodySmall
                property font selectedValueFont: fonts.bodyLarge
                property font recommendedValueFont: fonts.bodySmall
            }

            property QtObject small: QtObject {
                property real handleWidth: 16
                property real handleHeight: 16
                property real sliderHeight: 2
                property font rangeValueFont: fonts.bodyExtraSmall
                property font selectedValueFont: fonts.bodySmall
                property font recommendedValueFont: fonts.bodyExtraSmall
            }
        }

        property QtObject colors: QtObject {
            property QtObject accent: QtObject {
                property color handleBackground: colors.accentNormal
                property color handleBackgroundDisabled: colors.primary30
                property color handleBorder: colors.primary80
                property color sliderBackground: colors.primary20
                property color sliderBackgroundDisabled: colors.primary50
                property color sliderFill: colors.accentNormal
                property color sliderFillDisabled: colors.primary40
                property color rangeValue: colors.primary20
                property color selectedValue: colors.primary10
                property color recommendedValue: colors.primary30
            }
        }
    }

    property QtObject toggleButtons: QtObject {
        property QtObject sizes: QtObject {
            property QtObject medium: QtObject {
                property real iconWidth: 28
                property real iconHeight: 14
                property string iconAsset: "MediumToggle"
                property real spacing: 8
                property font textFont: fonts.bodyMedium
            }

            property QtObject small: QtObject {
                property real iconWidth: 24
                property real iconHeight: 12
                property string iconAsset: "SmallToggle"
                property real spacing: 4
                property font textFont: fonts.bodySmall
            }
        }
    }

    property QtObject dialogs: QtObject {
        property QtObject sizes: QtObject {
            property QtObject simpleNarrow: QtObject {
                property real width: 320
                property real headerLeftPadding: 16
                property real headerRightPadding: 16
                property real headerTopPadding: 16
                property real headerBottomPadding: 0
                property real headerHorizontalSpacing: 8
                property real headerVerticalSpacing: 0
                property real contentLeftPadding: 16
                property real contentRightPadding: 16
                property real contentTopPadding: 16
                property real contentBottomPadding: 20
                property real contentHorizontalSpacing: 0
                property real contentVerticalSpacing: 8
                property real footerLeftPadding: 16
                property real footerRightPadding: 16
                property real footerTopPadding: 0
                property real footerBottomPadding: 16
                property real footerHorizontalSpacing: 16
                property real footerVerticalSpacing: 16
                property font titleFont: fonts.titleMedium
                property font subtitleFont: fonts.bodyExtraLarge
                property font descriptionFont: fonts.bodyLarge
                property font noticeFont: fonts.bodyLarge
                property font imageHeadingFont: fonts.bodySmall
                property real iconWidth: 20
                property real iconHeight: 20
                property real headerIconWidth: 20
                property real headerIconHeight: 20
            }

            property QtObject simple: QtObject {
                property real width: 360
                property real headerLeftPadding: 16
                property real headerRightPadding: 16
                property real headerTopPadding: 16
                property real headerBottomPadding: 0
                property real headerHorizontalSpacing: 8
                property real headerVerticalSpacing: 0
                property real contentLeftPadding: 16
                property real contentRightPadding: 16
                property real contentTopPadding: 16
                property real contentBottomPadding: 20
                property real contentHorizontalSpacing: 0
                property real contentVerticalSpacing: 8
                property real footerLeftPadding: 16
                property real footerRightPadding: 16
                property real footerTopPadding: 0
                property real footerBottomPadding: 16
                property real footerHorizontalSpacing: 16
                property real footerVerticalSpacing: 16
                property font titleFont: fonts.titleMedium
                property font subtitleFont: fonts.bodyExtraLarge
                property font descriptionFont: fonts.bodyLarge
                property font noticeFont: fonts.bodyLarge
                property font imageHeadingFont: fonts.bodySmall
                property real iconWidth: 20
                property real iconHeight: 20
                property real headerIconWidth: 20
                property real headerIconHeight: 20
            }

            property QtObject descriptive: QtObject {
                property real width: 440
                property real headerLeftPadding: 16
                property real headerRightPadding: 16
                property real headerTopPadding: 16
                property real headerBottomPadding: 0
                property real headerHorizontalSpacing: 8
                property real headerVerticalSpacing: 0
                property real contentLeftPadding: 16
                property real contentRightPadding: 16
                property real contentTopPadding: 16
                property real contentBottomPadding: 20
                property real contentHorizontalSpacing: 16
                property real contentVerticalSpacing: 8
                property real footerLeftPadding: 16
                property real footerRightPadding: 16
                property real footerTopPadding: 0
                property real footerBottomPadding: 16
                property real footerHorizontalSpacing: 16
                property real footerVerticalSpacing: 16
                property font titleFont: fonts.titleMedium
                property font subtitleFont: fonts.bodyExtraLarge
                property font descriptionFont: fonts.bodyLarge
                property font noticeFont: fonts.bodyLarge
                property font imageHeadingFont: fonts.bodySmall
                property real iconWidth: 72
                property real iconHeight: 72
                property real headerIconWidth: 20
                property real headerIconHeight: 20
            }

            property QtObject descriptiveNarrow: QtObject {
                property real width: 360
                property real headerLeftPadding: 16
                property real headerRightPadding: 16
                property real headerTopPadding: 16
                property real headerBottomPadding: 0
                property real headerHorizontalSpacing: 8
                property real headerVerticalSpacing: 0
                property real contentLeftPadding: 16
                property real contentRightPadding: 16
                property real contentTopPadding: 16
                property real contentBottomPadding: 20
                property real contentHorizontalSpacing: 16
                property real contentVerticalSpacing: 8
                property real footerLeftPadding: 16
                property real footerRightPadding: 16
                property real footerTopPadding: 0
                property real footerBottomPadding: 16
                property real footerHorizontalSpacing: 16
                property real footerVerticalSpacing: 16
                property font titleFont: fonts.titleMedium
                property font subtitleFont: fonts.bodyExtraLarge
                property font descriptionFont: fonts.bodyLarge
                property font noticeFont: fonts.bodyLarge
                property font imageHeadingFont: fonts.bodySmall
                property real iconWidth: 72
                property real iconHeight: 72
                property real headerIconWidth: 20
                property real headerIconHeight: 20

            }

            property QtObject tall: QtObject {
                property real width: 360
                property real headerLeftPadding: 20
                property real headerRightPadding: 20
                property real headerTopPadding: 20
                property real headerBottomPadding: 0
                property real headerHorizontalSpacing: 0
                property real headerVerticalSpacing: 0
                property real contentLeftPadding: 20
                property real contentRightPadding: 20
                property real contentTopPadding: 20
                property real contentBottomPadding: 20
                property real contentHorizontalSpacing: 0
                property real contentVerticalSpacing: 8
                property real footerLeftPadding: 20
                property real footerRightPadding: 20
                property real footerTopPadding: 0
                property real footerBottomPadding: 20
                property real footerHorizontalSpacing: 0
                property real footerVerticalSpacing: 16
                property font titleFont: fonts.titleMedium
                property font subtitleFont: fonts.bodyExtraLarge
                property font descriptionFont: fonts.bodyLarge
                property font noticeFont: fonts.bodyLarge
                property font imageHeadingFont: fonts.bodySmall
                property real iconWidth: 96
                property real iconHeight: 96
                property real headerIconWidth: 20
                property real headerIconHeight: 20
            }

	    property QtObject tallAlert: QtObject {
                property real width: 320
                property real headerLeftPadding: 20
                property real headerRightPadding: 20
                property real headerTopPadding: 20
                property real headerBottomPadding: 0
                property real headerHorizontalSpacing: 0
                property real headerVerticalSpacing: 0
                property real contentLeftPadding: 20
                property real contentRightPadding: 20
                property real contentTopPadding: 20
                property real contentBottomPadding: 20
                property real contentHorizontalSpacing: 0
                property real contentVerticalSpacing: 8
                property real footerLeftPadding: 20
                property real footerRightPadding: 20
                property real footerTopPadding: 0
                property real footerBottomPadding: 40
                property real footerHorizontalSpacing: 0
                property real footerVerticalSpacing: 16
                property font titleFont: fonts.titleMedium
                property font subtitleFont: fonts.bodyExtraLarge
                property font descriptionFont: fonts.bodyLarge
                property font noticeFont: fonts.bodyLarge
                property font imageHeadingFont: fonts.bodySmall
                property real iconWidth: 72
                property real iconHeight: 72
                property real headerIconWidth: 20
                property real headerIconHeight: 20
            }

            property QtObject graphic: QtObject {
                property real width: 360
                property real headerLeftPadding: 0
                property real headerRightPadding: 0
                property real headerTopPadding: 0
                property real headerBottomPadding: 0
                property real headerHorizontalSpacing: 0
                property real headerVerticalSpacing: 0
                property real contentLeftPadding: 32
                property real contentRightPadding: 32
                property real contentTopPadding: 20
                property real contentBottomPadding: 24
                property real contentHorizontalSpacing: 0
                property real contentVerticalSpacing: 12
                property real footerLeftPadding: 32
                property real footerRightPadding: 32
                property real footerTopPadding: 0
                property real footerBottomPadding: 40
                property real footerHorizontalSpacing: 20
                property real footerVerticalSpacing: 20
                property font titleFont: fonts.titleLarge
                property font subtitleFont: fonts.bodyLarge
                property font descriptionFont: fonts.bodyLarge
                property font noticeFont: fonts.bodyLarge
                property font imageHeadingFont: fonts.bodySmall
                property real iconWidth: 360
                property real iconHeight: 200
                property real headerIconWidth: 20
                property real headerIconHeight: 20
            }

	    property QtObject graphicSimple: QtObject {
                property real width: 320
                property real headerLeftPadding: 0
                property real headerRightPadding: 0
                property real headerTopPadding: 20
                property real headerBottomPadding: 0
                property real headerHorizontalSpacing: 0
                property real headerVerticalSpacing: 0
                property real contentLeftPadding: 20
                property real contentRightPadding: 20
                property real contentTopPadding: 20
                property real contentBottomPadding: 20
                property real contentHorizontalSpacing: 0
                property real contentVerticalSpacing: 12
                property real footerLeftPadding: 20
                property real footerRightPadding: 20
                property real footerTopPadding: 0
                property real footerBottomPadding: 40
                property real footerHorizontalSpacing: 20
                property real footerVerticalSpacing: 20
                property font titleFont: fonts.titleLarge
                property font subtitleFont: fonts.bodyLarge
                property font descriptionFont: fonts.bodyLarge
                property font noticeFont: fonts.bodyLarge
                property font imageHeadingFont: fonts.bodySmall
                property real iconWidth: 72
                property real iconHeight: 72
                property real headerIconWidth: 20
                property real headerIconHeight: 20
            }
        }

        property QtObject colors: QtObject {
            property QtObject accent: QtObject {
                property color background: colors.primary80
                property color border: colors.primary60
                property color title: colors.primary10
                property color subtitle: colors.primary10
                property color description: colors.primary20
                property color notice: colors.warning
            }
        }
    }

    property QtObject tooltips: QtObject {
        property QtObject colors: QtObject {
            property QtObject accent: QtObject {
                property color background: colors.primary80
                property color border: colors.primary60
                property color text: colors.primary10
            }

            property QtObject secondary: QtObject {
                property color background: "#FFFFFF"
                property color border: "#000000"
                property color text: "#000000"
            }
        }
    }

    property QtObject scrollBars: QtObject {
        property QtObject colors: QtObject {
            property QtObject accent: QtObject {
                property color background: colors.primary50
                property color backgroundHover: colors.primary40
            }

            property QtObject secondary: QtObject {
                property color background: colors.primary10
                property color backgroundHover: colors.primary10
            }
        }
    }
}
