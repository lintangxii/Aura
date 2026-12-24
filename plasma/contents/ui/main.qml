import QtQuick
import org.kde.plasma.core as PlasmaCore
import org.kde.plasma.plasmoid

WallpaperItem {
    contextualActions: [
        PlasmaCore.Action {
            text: "Open Aura Studio"
            icon.name: "preferences-desktop-wallpaper"
            onTriggered: aura.openStudio()
        }
    ]

    Aura {
        id: aura
        anchors.fill: parent
    }
}
