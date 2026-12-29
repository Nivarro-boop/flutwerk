using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using System.Collections;
using UnityEngine.UIElements;
using UnityEngine.InputSystem;
namespace Flutwerk.Tests {
    public class RuntimeSmoke {
        static void Press(Button button){
            Assert.IsNotNull(button);
            using(var submit=NavigationSubmitEvent.GetPooled()){
                submit.target=button;button.SendEvent(submit);
            }
        }

        [UnityTest]
        public IEnumerator CityAndHudLoad(){
            yield return null;
            var player=Object.FindAnyObjectByType<Player>();
            if(!player){player=new GameObject("Test").AddComponent<Player>();yield return null;}
            Assert.IsNotNull(player.City);
            Assert.Greater(player.City.People.Count,1000);
            var root=player.GetComponent<UIDocument>().rootVisualElement;
            Assert.IsNotNull(root.Q("dock"));
            var tools=root.Q("toolbar").Query<Button>(className:"tool").ToList();
            Assert.AreEqual(14,tools.Count);
            foreach(var tool in tools)
                Assert.IsNotEmpty(tool.Q<Label>(className:"toolcaption").text);
            Assert.AreEqual(8,root.Q("topleft").Query<Button>(className:"round").ToList().Count);
            Assert.IsNotNull(root.Q("topright").Q<Button>(className:"round").Q<Label>());
            var nav=root.Q("rail").Query<Button>(className:"nav").ToList();
            // The settings button precedes Quit, with or without a recent save.
            var settings=nav[nav.Count-2];
            Press(settings);
            yield return null;
            Assert.IsTrue(settings.ClassListContains("on"));
            var page=root.Q("page");
            Assert.IsNotNull(page);
            Assert.AreEqual(3,page.Q<ScrollView>().contentContainer.Query<Slider>().ToList().Count);
            var close=page.Q(className:"header").Q<Button>();
            Press(close);
            yield return null;
            Assert.IsNull(root.Q("page"));

            nav=root.Q("rail").Query<Button>(className:"nav").ToList();
            Press(nav[nav.Count-5]);
            yield return null;
            Assert.AreEqual(4,root.Q("page").Query<Button>(className:"map").ToList().Count);
            Press(root.Q("page").Q<Button>(className:"primary"));
            yield return null;
            yield return null;
            Assert.IsTrue(tools[0].ClassListContains("on"));
            Assert.AreEqual(5,root.Query<Button>(className:"guideItem").ToList().Count);
            Press(root.Q<Button>(className:"fold"));
            yield return null;
            yield return null;
            Assert.AreEqual(1,root.Query<Button>(className:"guideItem").ToList().Count);
            var mapButton=root.Q("topleft").Q<Button>(className:"round");
            Press(mapButton);
            yield return null;
            var map=root.Q(className:"overview");
            Assert.IsNotNull(map);
            Assert.AreEqual(6,root.Query(className:"mapKey").ToList().Count);
            Press(mapButton);
            yield return null;
            Assert.IsNull(root.Q(className:"overview"));
            Press(tools[3]);
            yield return null;
            Assert.IsTrue(tools[3].ClassListContains("on"));
            Assert.IsNotNull(root.Q("tray").Q<Button>(className:"asset"));
            Press(root.Q("topright").Q<Button>(className:"round"));
            yield return null;
            Assert.IsNotNull(root.Q("left").Q<Label>(className:"shortcut"));
            Assert.IsNotNull(Camera.main);
            yield return null;

            // Eine Raste am Mausrad muss deutlich zoomen.
            var hidden=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
            float Read(string name)=>(float)typeof(Player).GetField(name,hidden).GetValue(player);
            InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            if(Keyboard.current==null)InputSystem.AddDevice<Keyboard>();
            var mouse=InputSystem.AddDevice<Mouse>();mouse.MakeCurrent();
            InputSystem.QueueDeltaStateEvent(mouse.position,new Vector2(Screen.width*.6f,Screen.height*.5f));
            yield return null;
            yield return null;
            float before=Read("destRange"),pace=Read("sensitivity");
            InputSystem.QueueDeltaStateEvent(mouse.scroll,new Vector2(0,1));
            yield return null;
            yield return null;
            Assert.AreEqual(Mathf.Exp(-.25f*pace),Read("destRange")/before,.01f);
            InputSystem.RemoveDevice(mouse);
            LogAssert.NoUnexpectedReceived();
        }
    }
}
