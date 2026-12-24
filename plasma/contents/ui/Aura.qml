import QtQuick
import QtQuick.Window
import QtWebEngine

Rectangle {
    id: root
    color: "#19162a"
    property alias wallpaper: wall
    property alias editor: studio.item

    function openStudio() {
        studio.active = true
        studio.item.show()
        studio.item.raise()
        studio.item.requestActivate()
    }

    WebEngineProfile {
        id: auraProfile
        offTheRecord: false
        storageName: "Aura-" + encodeURIComponent(root.Screen.name)
    }

    component Surface: WebEngineView {
        profile: auraProfile
        anchors.fill: parent
        backgroundColor: root.color
        settings.playbackRequiresUserGesture: false
        settings.localContentCanAccessRemoteUrls: false
        settings.localContentCanAccessFileUrls: true
        settings.webGLEnabled: true
        onNavigationRequested: function(request) {
            if (request.url.toString().split("?")[0] !== Qt.resolvedUrl("web/index.html").toString())
                request.reject()
        }
    }

    Surface {
        id: wall
        enabled: false
        url: Qt.resolvedUrl("web/index.html?wall")
    }

    Loader {
        id: studio
        active: false
        sourceComponent: Window {
            width: 1150
            height: 760
            title: "Aura Studio"
            property alias view: editorView
            onClosing: Qt.callLater(function() { studio.active = false })
            Surface {
                id: editorView
                url: Qt.resolvedUrl("web/index.html")
            }
        }
    }
}
